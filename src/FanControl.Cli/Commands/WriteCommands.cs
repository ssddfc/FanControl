using FanControl.Abstractions;
using FanControl.Drivers;
using FanControl.Drivers.Ec;
using FanControl.Domain;
using FanControl.Engine;

namespace FanControl.Cli.Commands;

/// <summary>受控写入、目标转速限幅与闭环控制验证。</summary>
internal static class WriteCommands
{
    public static int WriteTest(int rawValue, int holdSeconds, bool confirmed, CliReporter output)
    {
        if (rawValue < 30 || rawValue > 193)
        {
            output.Write($"raw 必须在 30–193（首次写入测试不允许 15/关闭）：{rawValue}");
            return 64;
        }

        if (holdSeconds < 1 || holdSeconds > 30)
        {
            output.Write($"--seconds 必须在 1–30：{holdSeconds}");
            return 64;
        }

        if (!confirmed)
        {
            output.Write($"[dry-run] 计划：写 raw {rawValue}，保持 {holdSeconds}s，然后 D5/10 恢复自动。");
            output.Write("确认后加 --yes 执行。");
            return 0;
        }

        return RunWriteTest(rawValue, holdSeconds, output);
    }

    private static int RunWriteTest(int rawValue, int holdSeconds, CliReporter output)
    {
        Result<InpOutClient> port = InpOutClient.Open();
        if (!port.IsOk)
        {
            output.Write($"驱动不可用：{port.Error}");
            return 3;
        }

        using InpOutClient client = port.Value;
        EcController ec = new(new InpOutPortIo(client), new SystemClock());

        Result<Unit> init = ec.Initialize();
        if (!init.IsOk)
        {
            output.Write($"EC 初始化失败：{init.Error}");
            return 3;
        }

        output.Write($"写入前    {Describe(ec)}");

        bool restored = false;
        try
        {
            Result<Unit> write = ec.SetDutyRaw(rawValue);
            if (!write.IsOk)
            {
                output.Write($"写入失败：{write.Error}");
                return 4;
            }

            output.Write($"已写 raw {rawValue}，保持 {holdSeconds}s ...");
            Thread.Sleep(TimeSpan.FromSeconds(holdSeconds));
            output.Write($"写入中    {Describe(ec)}");
        }
        finally
        {
            Result<Unit> restore = ec.RestoreAuto();
            restored = restore.IsOk;
            output.Write(restore.IsOk ? "已恢复自动（D5/10）" : $"恢复自动失败：{restore.Error}");
        }

        Thread.Sleep(TimeSpan.FromSeconds(2));
        output.Write($"恢复后+2s {Describe(ec)}");
        Thread.Sleep(TimeSpan.FromSeconds(6));
        output.Write($"恢复后+8s {Describe(ec)}");

        return restored ? 0 : 4;
    }

    public static int TargetTest(int rpm, int holdSeconds, bool confirmed, CliReporter output)
    {
        if (rpm is < 0 or > 20_000)
        {
            output.Write($"--rpm 必须在 0–20000：{rpm}");
            return 64;
        }

        int fan0Target = FanLimits.Clamp(0, rpm);
        int fan1Target = FanLimits.Clamp(1, rpm);

        if (!confirmed)
        {
            output.Write($"[dry-run] 请求 {rpm} RPM → 限幅后 风扇0 {fan0Target} / 风扇1 {fan1Target}");
            output.Write($"硬上限：风扇0 {FanLimits.MaxFan0Rpm} / 风扇1 {FanLimits.MaxFan1Rpm}。加 --yes 执行。");
            return 0;
        }

        return RunTargetTest(rpm, fan0Target, fan1Target, holdSeconds, output);
    }

    private static int RunTargetTest(int rpm, int fan0Target, int fan1Target, int holdSeconds, CliReporter output)
    {
        Result<InpOutClient> port = InpOutClient.Open();
        if (!port.IsOk)
        {
            output.Write($"驱动不可用：{port.Error}");
            return 3;
        }

        using InpOutClient client = port.Value;
        EcController ec = new(new InpOutPortIo(client), new SystemClock());

        Result<Unit> init = ec.Initialize();
        if (!init.IsOk)
        {
            output.Write($"EC 初始化失败：{init.Error}");
            return 3;
        }

        output.Write($"起始      {Describe(ec)}");
        output.Write($"请求      {rpm} RPM → 风扇0 {fan0Target} / 风扇1 {fan1Target}");

        int max0 = 0;
        int max1 = 0;

        try
        {
            Result<Unit> fan0 = ec.SetTargetRpm(0, fan0Target);
            Result<Unit> fan1 = ec.SetTargetRpm(1, fan1Target);
            if (!fan0.IsOk || !fan1.IsOk)
            {
                output.Write($"设定目标失败：{(fan0.IsOk ? fan1.Error : fan0.Error)}");
                return 4;
            }

            (max0, max1) = SampleTargets(ec, holdSeconds, output);
        }
        finally
        {
            Result<Unit> restore = ec.RestoreAuto();
            output.Write(restore.IsOk ? "已恢复自动（D5/10）" : $"恢复自动失败：{restore.Error}");
        }

        Thread.Sleep(TimeSpan.FromSeconds(2));
        output.Write($"恢复后    {Describe(ec)}");
        output.Write(string.Empty);
        output.Write($"实测峰值  风扇0 {max0} / 风扇1 {max1}");
        output.Write($"硬上限    风扇0 {FanLimits.MaxFan0Rpm} / 风扇1 {FanLimits.MaxFan1Rpm}");

        bool withinLimits = max0 <= FanLimits.MaxFan0Rpm + 50 && max1 <= FanLimits.MaxFan1Rpm + 50;
        return withinLimits ? 0 : 4;
    }

    private static (int Max0, int Max1) SampleTargets(EcController ec, int holdSeconds, CliReporter output)
    {
        int max0 = 0;
        int max1 = 0;

        for (int i = 1; i <= holdSeconds; i++)
        {
            Thread.Sleep(TimeSpan.FromSeconds(1));
            Result<(byte Low, byte High)> b0 = ec.ReadRpmBytes(0);
            Result<(byte Low, byte High)> b1 = ec.ReadRpmBytes(1);
            int rpm0 = b0.IsOk ? b0.Value.Low + (256 * b0.Value.High) : 0;
            int rpm1 = b1.IsOk ? b1.Value.Low + (256 * b1.Value.High) : 0;
            max0 = Math.Max(max0, rpm0);
            max1 = Math.Max(max1, rpm1);
            output.Write($"  t+{i}s  风扇0 {rpm0,5} RPM  风扇1 {rpm1,5} RPM");
        }

        return (max0, max1);
    }

    public static int ControlTest(int seconds, bool confirmed, CliReporter output)
    {
        if (seconds is < 5 or > 600)
        {
            output.Write($"--duration 必须在 5–600：{seconds}");
            return 64;
        }

        if (!confirmed)
        {
            output.Write($"[dry-run] 闭环控制 {seconds}s：温度 → 曲线 → 限幅(7163/6933) → 限速(800 RPM/s) → D7/D8，退出时恢复自动。");
            output.Write("加 --yes 执行。");
            return 0;
        }

        return RunControlTest(seconds, output);
    }

    private static int RunControlTest(int seconds, CliReporter output)
    {
        FanCurve? curve = CreateCurve(output);
        if (curve is null)
        {
            return 3;
        }

        Result<CpuTemperatureSource> temperature = CpuTemperatureSource.Create();
        if (!temperature.IsOk)
        {
            output.Write($"温度源不可用：{temperature.Error}");
            return 3;
        }

        using CpuTemperatureSource source = temperature.Value;

        Result<InpOutClient> port = InpOutClient.Open();
        if (!port.IsOk)
        {
            output.Write($"驱动不可用：{port.Error}");
            return 3;
        }

        using InpOutClient client = port.Value;
        SystemClock clock = new();
        EcFanReader fans = new(new InpOutPortIo(client), clock);
        using ControlEngine engine = new(source, fans, clock, NullLog.Instance, TimeSpan.FromSeconds(1), curve);

        Result<Unit> started = engine.Start();
        if (!started.IsOk)
        {
            output.Write($"启动失败：{started.Error}");
            return 3;
        }

        SystemSnapshot last = engine.Snapshot;
        try
        {
            LogSnapshots(engine, seconds, output);
        }
        finally
        {
            last = engine.Snapshot;
            engine.Stop();
        }

        Thread.Sleep(TimeSpan.FromSeconds(2));
        output.Write($"已停止并恢复自动；停止前实测 {last.Fan0Rpm?.ToString() ?? "-"} RPM");
        return 0;
    }

    private static void LogSnapshots(ControlEngine engine, int seconds, CliReporter output)
    {
        for (int i = 1; i <= seconds; i++)
        {
            Thread.Sleep(TimeSpan.FromSeconds(1));
            SystemSnapshot snapshot = engine.Snapshot;
            string target = snapshot.TargetFan0Rpm is { } t ? $"{t} RPM" : "-";
            string rpm = snapshot.Fan0Rpm is { } r ? $"{r} RPM" : "-";
            output.Write($"t+{i,2}s  {snapshot.State,-10} 温度 {(snapshot.CpuCelsius is { } c ? $"{c:0.0}" : "-"),5} °C  目标 {target,9}  实测 {rpm,9}");
        }
    }

    private static FanCurve? CreateCurve(CliReporter output)
    {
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
            output.Write($"曲线无效：{curveError}");
            return null;
        }

        return curve;
    }

    private static string Describe(EcController ec)
    {
        Result<byte> mode = ec.ReadMode();
        Result<byte> flag = ec.ReadCustomCurveFlag();
        Result<int> fan0 = ec.ReadRpm(0);
        Result<int> fan1 = ec.ReadRpm(1);

        string modeText = mode.IsOk ? $"0x{mode.Value:X2}" : "读取失败";
        string flagText = flag.IsOk ? $"0x{flag.Value:X2}" : "读取失败";
        string fan0Text = fan0.IsOk ? $"{fan0.Value} RPM" : "读取失败";
        string fan1Text = fan1.IsOk ? $"{fan1.Value} RPM" : "读取失败";
        return $"模式 {modeText}  曲线标志 {flagText}  风扇0 {fan0Text}  风扇1 {fan1Text}";
    }
}
