using FanControl.Abstractions;
using FanControl.Domain;
using FanControl.Drivers;
using FanControl.Drivers.Audio;
using FanControl.Drivers.Ec;
using FanControl.Engine;

namespace FanControl.Cli;

/// <summary>声学诊断：用麦克风 + EC 转速判定停转阈值、脉冲现象。</summary>
internal static class AcousticTests
{
    public static int Stall(
        Action<string> write,
        int deviceIndex,
        int fromRpm,
        int toRpm,
        int step,
        int holdSeconds,
        bool confirmed)
    {
        if (step <= 0 || fromRpm <= toRpm || holdSeconds < 2)
        {
            write("参数无效：要求 step>0、from>to、hold>=2");
            return 64;
        }

        if (!confirmed)
        {
            write($"[dry-run] 目标从 {fromRpm} 降到 {toRpm}（步长 {step}，每档 {holdSeconds}s），");
            write("声学 + 转速判定停转，结束 D5/10 恢复自动。加 --yes 执行。");
            return 0;
        }

        IReadOnlyList<AudioDevice> devices = AudioCapture.Enumerate();
        if (deviceIndex < 0 || deviceIndex >= devices.Count)
        {
            write($"--device 超出范围 0–{Math.Max(0, devices.Count - 1)}");
            return 64;
        }

        Result<AudioCapture> audio = AudioCapture.Open(deviceIndex);
        if (!audio.IsOk)
        {
            write($"麦克风打开失败：{audio.Error}");
            return 3;
        }

        using AudioCapture capture = audio.Value;
        write($"麦克风 [{deviceIndex}] {devices[deviceIndex].Name}  采样率 {capture.SampleRate} Hz");

        Result<InpOutClient> port = InpOutClient.Open();
        if (!port.IsOk)
        {
            write($"驱动不可用：{port.Error}");
            return 3;
        }

        using InpOutClient client = port.Value;
        EcController ec = new(new InpOutPortIo(client), new SystemClock());

        Result<Unit> init = ec.Initialize();
        if (!init.IsOk)
        {
            write($"EC 初始化失败：{init.Error}");
            return 3;
        }

        Result<MsrTelemetry> telemetry = MsrTelemetry.Create(new SystemClock());
        if (!telemetry.IsOk)
        {
            write($"MSR 不可用：{telemetry.Error}");
            return 3;
        }

        using MsrTelemetry msr = telemetry.Value;
        ec.RestoreAuto();

        int lowestStable = -1;
        int stallAt = -1;
        double previousDb = double.NaN;

        try
        {
            for (int target = fromRpm; target >= toRpm; target -= step)
            {
                Result<double> temp = msr.ReadCpuCelsius();
                double celsius = temp.IsOk ? temp.Value : double.NaN;
                if (temp.IsOk && temp.Value > 75)
                {
                    write($"温度 {temp.Value:0.0} °C 过高，提前结束（安全阈值 75 °C）");
                    break;
                }

                Result<Unit> write0 = ec.SetTargetRpm(0, target);
                Result<Unit> write1 = ec.SetTargetRpm(1, target);
                if (!write0.IsOk || !write1.IsOk)
                {
                    write($"设定 {target} RPM 失败：{(write0.IsOk ? write1.Error : write0.Error)}");
                    break;
                }

                Thread.Sleep(TimeSpan.FromSeconds(holdSeconds));

                Result<(byte Low, byte High)> raw0 = ec.ReadRpmBytes(0);
                Result<(byte Low, byte High)> raw1 = ec.ReadRpmBytes(1);
                int rpm0 = raw0.IsOk ? raw0.Value.Low + (256 * raw0.Value.High) : -1;
                int rpm1 = raw1.IsOk ? raw1.Value.Low + (256 * raw1.Value.High) : -1;
                double db = AverageDb(capture, 800);

                string note = string.Empty;
                if (!double.IsNaN(previousDb) && db < previousDb - 10 && rpm0 > 100)
                {
                    note = "  ← 声学骤降但转速读数仍高，读数可能不可靠";
                }

                write($"{target,5} 目标 → 实测 {rpm0,5}/{rpm1,5} RPM  {db,7:0.0} dB  温度 {celsius,5:0.0} °C{note}");

                if (rpm0 < 100 || rpm1 < 100)
                {
                    stallAt = target;
                    break;
                }

                lowestStable = target;
                previousDb = db;
            }
        }
        finally
        {
            Result<Unit> restore = ec.RestoreAuto();
            write(restore.IsOk ? "已恢复自动（D5/10）" : $"恢复自动失败：{restore.Error}");
        }

        write(string.Empty);
        write(lowestStable > 0 ? $"最低稳定转速：{lowestStable} RPM" : "未找到稳定转速");
        write(stallAt > 0 ? $"停转阈值：{stallAt} RPM（该档实测出现 0 或 <100 RPM）" : "未触发停转");
        return 0;
    }

    public static int Pulse(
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

        Result<InpOutClient> port = InpOutClient.Open();
        if (!port.IsOk)
        {
            write($"驱动不可用：{port.Error}");
            return 3;
        }

        using InpOutClient client = port.Value;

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

        Result<CpuTemperatureSource> temperature = CpuTemperatureSource.Create();
        if (!temperature.IsOk)
        {
            write($"温度源不可用：{temperature.Error}");
            return 3;
        }

        using CpuTemperatureSource source = temperature.Value;
        SystemClock clock = new();
        EcFanReader fans = new(new InpOutPortIo(client), clock);
        using ControlEngine engine = new(source, fans, clock, NullLog.Instance, TimeSpan.FromMilliseconds(250), curve);

        Result<Unit> started = engine.Start();
        if (!started.IsOk)
        {
            write($"启动失败：{started.Error}");
            return 3;
        }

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
        engine.Stop();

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

    private static double AverageDb(AudioCapture capture, int milliseconds)
    {
        int samples = Math.Max(1, milliseconds / 100);
        double sum = 0;

        for (int i = 0; i < samples; i++)
        {
            Thread.Sleep(100);
            sum += capture.LastDb;
        }

        return sum / samples;
    }
}
