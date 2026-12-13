using System.Text.Json;
using FanControl.Abstractions;
using FanControl.Drivers;
using FanControl.Drivers.Ec;
using FanControl.Domain;
using FanControl.Engine;

namespace FanControl.Cli.Commands;

/// <summary>只读诊断、自动模式恢复、梯度写入与 RPM 编码验证。</summary>
internal static class TelemetryCommands
{
    public static int Doctor(bool asJson, CliReporter output)
    {
        Result<InpOutClient> port = InpOutClient.Open();
        if (!port.IsOk)
        {
            // 一次把两个驱动都报出来：全新系统常见只缺一个（P-16）。
            Result<CpuTemperatureSource> temperatureProbe = CpuTemperatureSource.Create();
            if (temperatureProbe.IsOk)
            {
                temperatureProbe.Value.Dispose();
            }

            output.Write($"驱动不可用：{port.Error}");
            output.Write(temperatureProbe.IsOk
                ? "温度源 PawnIO：可用"
                : $"温度源 PawnIO 也不可用：{temperatureProbe.Error}");
            return 3;
        }

        using InpOutClient client = port.Value;

        Result<CpuTemperatureSource> temperature = CpuTemperatureSource.Create();
        if (!temperature.IsOk)
        {
            output.Write($"温度源不可用：{temperature.Error}");
            return 3;
        }

        using CpuTemperatureSource source = temperature.Value;

        SystemClock clock = new();
        EcFanReader fans = new(new InpOutPortIo(client), clock);
        using ControlEngine engine = new(source, fans, clock, NullLog.Instance, TimeSpan.FromMilliseconds(500));

        Result<Unit> started = engine.Start();
        if (!started.IsOk)
        {
            output.Write($"启动失败：{started.Error}");
            return 3;
        }

        Thread.Sleep(1200);
        SystemSnapshot snapshot = engine.Snapshot;
        engine.Stop();

        if (asJson)
        {
            output.Write(JsonSerializer.Serialize(snapshot, new JsonSerializerOptions { WriteIndented = true }));
        }
        else
        {
            output.Write($"时间      {snapshot.Timestamp.ToLocalTime():yyyy-MM-dd HH:mm:ss}");
            output.Write($"状态      {snapshot.State}");
            output.Write($"CPU 温度  {(snapshot.CpuCelsius is { } c ? $"{c:0.0} °C" : "-")}");
            output.Write($"风扇 0    {(snapshot.Fan0Rpm is { } f0 ? $"{f0} RPM" : "-")}");
            output.Write($"风扇 1    {(snapshot.Fan1Rpm is { } f1 ? $"{f1} RPM" : "-")}");
            output.Write($"EC 模式   {(snapshot.EcMode is { } m ? $"0x{m:X2}" : "-")}");
            if (snapshot.Message is not null)
            {
                output.Write($"消息      {snapshot.Message}");
            }
        }

        return snapshot.IsHealthy ? 0 : 4;
    }

    public static int Auto(CliReporter output)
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

        output.Write($"当前      {Describe(ec)}");
        Result<Unit> restore = ec.RestoreAuto();
        output.Write(restore.IsOk ? "已发送 D5/10，观察 30s" : $"恢复失败：{restore.Error}");

        for (int i = 1; i <= 10; i++)
        {
            Thread.Sleep(TimeSpan.FromSeconds(3));
            output.Write($"+{i * 3,2}s     {Describe(ec)}");
        }

        return restore.IsOk ? 0 : 4;
    }

    public static int Sweep(string csv, int holdSeconds, bool confirmed, CliReporter output)
    {
        List<int> values = new();
        foreach (string part in csv.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (int.TryParse(part, out int value) && value is >= 15 and <= 193)
            {
                values.Add(value);
            }
        }

        if (values.Count == 0)
        {
            output.Write("--values 需要逗号分隔的 raw 列表（15–193）");
            return 64;
        }

        if (!confirmed)
        {
            output.Write($"[dry-run] 将依次写入：{string.Join(", ", values)}，每档保持 {holdSeconds}s。加 --yes 执行。");
            return 0;
        }

        return RunSweep(values, holdSeconds, output);
    }

    private static int RunSweep(List<int> values, int holdSeconds, CliReporter output)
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

        try
        {
            foreach (int value in values)
            {
                Result<Unit> write = ec.SetDutyRaw(value);
                if (!write.IsOk)
                {
                    output.Write($"raw {value} 写入失败：{write.Error}");
                    break;
                }

                Thread.Sleep(TimeSpan.FromSeconds(2));
                output.Write($"raw {value,3} 开始采样");
                for (int sample = 0; sample < 4; sample++)
                {
                    output.Write($"  {value,3} t+{sample * 0.4:0.0}s  {RawRpm(ec)}");
                    Thread.Sleep(TimeSpan.FromMilliseconds(400));
                }

                Thread.Sleep(TimeSpan.FromSeconds(Math.Max(0, holdSeconds - 2)));
            }
        }
        finally
        {
            Result<Unit> restore = ec.RestoreAuto();
            output.Write(restore.IsOk ? "已恢复自动（D5/10）" : $"恢复自动失败：{restore.Error}");
        }

        Thread.Sleep(TimeSpan.FromSeconds(3));
        output.Write($"恢复后    {Describe(ec)}");
        return 0;
    }

    public static int RpmTest(int rpm, int holdSeconds, bool confirmed, CliReporter output)
    {
        if (rpm is < 500 or > 8000)
        {
            output.Write($"--rpm 必须在 500–8000：{rpm}");
            return 64;
        }

        if (!confirmed)
        {
            output.Write($"[dry-run] 设定风扇 0/1 目标 {rpm} RPM，保持 {holdSeconds}s，然后 D5/10 恢复。加 --yes 执行。");
            return 0;
        }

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

        try
        {
            Result<Unit> fan0 = ec.SetTargetRpm(0, rpm);
            Result<Unit> fan1 = ec.SetTargetRpm(1, rpm);
            if (!fan0.IsOk || !fan1.IsOk)
            {
                output.Write($"设定目标失败：{(fan0.IsOk ? fan1.Error : fan0.Error)}");
                return 4;
            }

            for (int i = 1; i <= holdSeconds; i++)
            {
                Thread.Sleep(TimeSpan.FromSeconds(1));
                output.Write($"  t+{i}s  {RawRpm(ec)}");
            }
        }
        finally
        {
            Result<Unit> restore = ec.RestoreAuto();
            output.Write(restore.IsOk ? "已恢复自动（D5/10）" : $"恢复自动失败：{restore.Error}");
        }

        Thread.Sleep(TimeSpan.FromSeconds(3));
        output.Write($"恢复后    {Describe(ec)}");
        return 0;
    }

    private static string RawRpm(EcController ec)
    {
        Result<(byte Low, byte High)> fan0 = ec.ReadRpmBytes(0);
        Result<(byte Low, byte High)> fan1 = ec.ReadRpmBytes(1);

        string Text(Result<(byte Low, byte High)> r)
        {
            if (!r.IsOk)
            {
                return "读取失败";
            }

            int count = r.Value.Low + (256 * r.Value.High);
            int? rpm = FanControl.Domain.EcRpm.FromCount(count);
            return $"lo=0x{r.Value.Low:X2} hi=0x{r.Value.High:X2} count={count} rpm={(rpm is null ? "?" : rpm.ToString())}";
        }

        return $"f0[{Text(fan0)}] f1[{Text(fan1)}]";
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
