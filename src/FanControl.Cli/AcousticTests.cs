using FanControl.Abstractions;
using FanControl.Domain;
using FanControl.Drivers;
using FanControl.Drivers.Audio;
using FanControl.Drivers.Ec;
using FanControl.Engine;
using FanControl.Host;

namespace FanControl.Cli;

/// <summary>声学诊断：用麦克风 + EC 转速判定停转阈值、脉冲现象。</summary>
internal static partial class AcousticTests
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
