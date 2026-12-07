using FanControl.Abstractions;
using FanControl.Domain;
using FanControl.Drivers;
using FanControl.Drivers.Audio;
using FanControl.Engine;
using FanControl.Host;

namespace FanControl.Cli;

internal static partial class AcousticTests
{    public static int Pulse(
        Action<string> write,
        int durationSeconds,
        int burstSeconds,
        int intervalSeconds,
        int deviceIndex,
        bool confirmed)
    {
        if (!confirmed)
        {
            write($"[dry-run] 闭环控制 {durationSeconds}s，每 {intervalSeconds}s 注入 {burstSeconds}s 瞬时负载，");
            write("记录目标/实测转速，检测“先冲高再骤降”的脉冲；结束恢复自动。加 --yes 执行。");
            return 0;
        }

        bool curveOk = FanCurve.TryCreate(
            new[]
            {
                new FanCurvePoint(40, 1500),
                new FanCurvePoint(55, 3000),
                new FanCurvePoint(70, 5500),
                new FanCurvePoint(85, 7000),
                new FanCurvePoint(100, 7163),
            },
            out FanCurve? curve,
            out string? curveError);

        if (!curveOk || curve is null)
        {
            write($"曲线无效：{curveError}");
            return 3;
        }

        ControlSettingsConfig settings = new() { TickMs = 250 };
        Result<FanRuntime> created = FanRuntime.Start(curve, settings);
        if (!created.IsOk)
        {
            write($"启动失败：{created.Error}");
            return 3;
        }

        using FanRuntime runtime = created.Value;
        ControlEngine engine = runtime.Engine;

        using CancellationTokenSource cts = new();
        int burstThreads = Math.Max(2, Environment.ProcessorCount / 4);

        Thread burster = new(() =>
        {
            while (!cts.IsCancellationRequested)
            {
                Thread.Sleep(TimeSpan.FromSeconds(intervalSeconds));
                CancellationTokenSource burstCts = new(TimeSpan.FromSeconds(burstSeconds));
                List<Thread> workers = new();

                for (int i = 0; i < burstThreads; i++)
                {
                    Thread worker = new(() =>
                    {
                        double x = 1.0;
                        while (!burstCts.IsCancellationRequested)
                        {
                            x = Math.Sqrt(x + 1.0001);
                        }
                    })
                    {
                        IsBackground = true,
                    };
                    worker.Start();
                    workers.Add(worker);
                }

                foreach (Thread worker in workers)
                {
                    worker.Join(TimeSpan.FromSeconds(burstSeconds + 1));
                }

                burstCts.Dispose();
            }
        })
        {
            IsBackground = true,
            Name = "FanControl.Burst",
        };
        burster.Start();

        List<(double T, int Target, int Rpm)> samples = new();
        System.Diagnostics.Stopwatch watch = System.Diagnostics.Stopwatch.StartNew();
        write($"闭环 + 瞬时负载（{burstThreads} 线程 × {burstSeconds}s，每 {intervalSeconds}s），共 {durationSeconds}s");

        while (watch.Elapsed.TotalSeconds < durationSeconds)
        {
            Thread.Sleep(250);
            SystemSnapshot snapshot = engine.Snapshot;
            samples.Add((watch.Elapsed.TotalSeconds, snapshot.TargetFan0Rpm ?? -1, snapshot.Fan0Rpm ?? -1));
        }

        cts.Cancel();

        int worstRise = 0;
        int worstDrop = 0;
        int pulses = 0;

        for (int index = 0; index < samples.Count; index++)
        {
            (double T, int Target, int Rpm) sample = samples[index];
            if (index % 8 != 0)
            {
                continue;
            }

            write($"t={sample.T,5:0.0}s  目标 {sample.Target,5}  实测 {sample.Rpm,5} RPM");
        }

        for (int index = 1; index < samples.Count - 8; index++)
        {
            int baseline = samples[index].Rpm;
            int peak = baseline;
            int peakIndex = index;

            for (int j = index; j < Math.Min(samples.Count, index + 24); j++)
            {
                if (samples[j].Rpm > peak)
                {
                    peak = samples[j].Rpm;
                    peakIndex = j;
                }
            }

            int trough = peak;
            for (int j = peakIndex; j < Math.Min(samples.Count, peakIndex + 24); j++)
            {
                trough = Math.Min(trough, samples[j].Rpm);
            }

            int rise = peak - baseline;
            int drop = peak - trough;
            worstRise = Math.Max(worstRise, rise);
            worstDrop = Math.Max(worstDrop, drop);

            if (rise >= 300 && drop >= 300)
            {
                pulses++;
                write($"脉冲候选：t={samples[index].T:0.0}s 基线 {baseline} → 峰值 {peak} → 谷值 {trough}");
                index = peakIndex + 8;
            }
        }

        write(string.Empty);
        write($"最大上升 {worstRise} RPM   最大回落 {worstDrop} RPM   脉冲次数 {pulses}");
        write(pulses == 0 ? "未检测到“冲高后骤降”的脉冲" : "检测到脉冲，需要加迟滞或限制控制增益");
        return 0;
    }
}
