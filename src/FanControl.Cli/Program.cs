using System.Text;
using System.Text.Json;
using FanControl.Abstractions;
using FanControl.Drivers;
using FanControl.Drivers.Ec;
using FanControl.Engine;

Console.OutputEncoding = Encoding.UTF8;

string? outPath = null;
List<string>? fileLines = null;

for (int i = 0; i < args.Length - 1; i++)
{
    if (args[i] == "--out")
    {
        outPath = args[i + 1];
    }
}

int raw = 120;
int seconds = 4;
int rpmTarget = 4000;
bool confirmed = args.Contains("--yes");
string values = "30,60,90,120,150,180,193";
for (int i = 0; i < args.Length - 1; i++)
{
    if (args[i] == "--raw" && int.TryParse(args[i + 1], out int parsedRaw))
    {
        raw = parsedRaw;
    }

    if (args[i] == "--seconds" && int.TryParse(args[i + 1], out int parsedSeconds))
    {
        seconds = parsedSeconds;
    }

    if (args[i] == "--values")
    {
        values = args[i + 1];
    }

    if (args[i] == "--rpm" && int.TryParse(args[i + 1], out int parsedRpm))
    {
        rpmTarget = parsedRpm;
    }
}

void Write(string text)
{
    Console.WriteLine(text);
    fileLines?.Add(text);
}

string command = args.Length > 0 && !args[0].StartsWith('-') ? args[0] : "doctor";
bool json = args.Contains("--json");

int exitCode = command switch
{
    "doctor" => Doctor(json),
    "write-test" => WriteTest(raw, seconds, confirmed),
    "auto" => AutoRestore(),
    "sweep" => Sweep(values, seconds, confirmed),
    "rpm-test" => RpmTest(rpmTarget, seconds, confirmed),
    _ => Usage(),
};

if (outPath is not null)
{
    string? directory = Path.GetDirectoryName(outPath);
    if (!string.IsNullOrEmpty(directory))
    {
        Directory.CreateDirectory(directory);
    }

    File.WriteAllLines(outPath, fileLines ?? new List<string>(), new UTF8Encoding(true));
}

return exitCode;

int Usage()
{
    Console.WriteLine("fanctl 0.1.0-dev");
    Console.WriteLine("用法：");
    Console.WriteLine("  fanctl doctor [--json] [--out <文件>]   读取温度/转速/模式并汇报");
    Console.WriteLine("  fanctl write-test [--raw 30-193] [--seconds N] [--yes] [--out <文件>]");
    Console.WriteLine("      受控写入测试：写 raw → 保持 N 秒 → 读转速 → D5/10 恢复自动");
    Console.WriteLine("      不带 --yes 只打印计划（dry-run）");
    Console.WriteLine("  fanctl auto [--out <文件>]   发送 D5/10 并观察 30 秒转速回落");
    Console.WriteLine("  fanctl sweep --values 30,60,90,120 [,..] [--seconds N] [--yes] [--out <文件>]");
    Console.WriteLine("      梯度写入并打印原始高低字节，用于校准转速读取");
    Console.WriteLine("  fanctl rpm-test --rpm 5000 [--seconds N] [--yes] [--out <文件>]");
    Console.WriteLine("      用 D7/D8 设定目标转速，验证转速编码（读取原始字节）");
    return 64;
}

int Sweep(string csv, int holdSeconds, bool confirmed)
{
    fileLines = new List<string>();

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
        Write("--values 需要逗号分隔的 raw 列表（15–193）");
        return 64;
    }

    if (!confirmed)
    {
        Write($"[dry-run] 将依次写入：{string.Join(", ", values)}，每档保持 {holdSeconds}s。加 --yes 执行。");
        return 0;
    }

    Result<InpOutClient> port = InpOutClient.Open();
    if (!port.IsOk)
    {
        Write($"驱动不可用：{port.Error}");
        return 3;
    }

    using InpOutClient client = port.Value;
    EcController ec = new(new InpOutPortIo(client), new SystemClock());

    Result<Unit> init = ec.Initialize();
    if (!init.IsOk)
    {
        Write($"EC 初始化失败：{init.Error}");
        return 3;
    }

    Write($"起始      {Describe(ec)}");

    try
    {
        foreach (int value in values)
        {
            Result<Unit> write = ec.SetDutyRaw(value);
            if (!write.IsOk)
            {
                Write($"raw {value} 写入失败：{write.Error}");
                break;
            }

            Thread.Sleep(TimeSpan.FromSeconds(2));
            Write($"raw {value,3} 开始采样");
            for (int sample = 0; sample < 4; sample++)
            {
                Write($"  {value,3} t+{sample * 0.4:0.0}s  {RawRpm(ec)}");
                Thread.Sleep(TimeSpan.FromMilliseconds(400));
            }

            Thread.Sleep(TimeSpan.FromSeconds(Math.Max(0, holdSeconds - 2)));
        }
    }
    finally
    {
        Result<Unit> restore = ec.RestoreAuto();
        Write(restore.IsOk ? "已恢复自动（D5/10）" : $"恢复自动失败：{restore.Error}");
    }

    Thread.Sleep(TimeSpan.FromSeconds(3));
    Write($"恢复后    {Describe(ec)}");
    return 0;
}

int RpmTest(int rpm, int holdSeconds, bool confirmed)
{
    fileLines = new List<string>();

    if (rpm is < 500 or > 8000)
    {
        Write($"--rpm 必须在 500–8000：{rpm}");
        return 64;
    }

    if (!confirmed)
    {
        Write($"[dry-run] 设定风扇 0/1 目标 {rpm} RPM，保持 {holdSeconds}s，然后 D5/10 恢复。加 --yes 执行。");
        return 0;
    }

    Result<InpOutClient> port = InpOutClient.Open();
    if (!port.IsOk)
    {
        Write($"驱动不可用：{port.Error}");
        return 3;
    }

    using InpOutClient client = port.Value;
    EcController ec = new(new InpOutPortIo(client), new SystemClock());

    Result<Unit> init = ec.Initialize();
    if (!init.IsOk)
    {
        Write($"EC 初始化失败：{init.Error}");
        return 3;
    }

    Write($"起始      {Describe(ec)}");

    try
    {
        Result<Unit> fan0 = ec.SetTargetRpm(0, rpm);
        Result<Unit> fan1 = ec.SetTargetRpm(1, rpm);
        if (!fan0.IsOk || !fan1.IsOk)
        {
            Write($"设定目标失败：{(fan0.IsOk ? fan1.Error : fan0.Error)}");
            return 4;
        }

        for (int i = 1; i <= holdSeconds; i++)
        {
            Thread.Sleep(TimeSpan.FromSeconds(1));
            Write($"  t+{i}s  {RawRpm(ec)}");
        }
    }
    finally
    {
        Result<Unit> restore = ec.RestoreAuto();
        Write(restore.IsOk ? "已恢复自动（D5/10）" : $"恢复自动失败：{restore.Error}");
    }

    Thread.Sleep(TimeSpan.FromSeconds(3));
    Write($"恢复后    {Describe(ec)}");
    return 0;
}

string RawRpm(EcController ec)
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

int AutoRestore()
{
    fileLines = new List<string>();

    Result<InpOutClient> port = InpOutClient.Open();
    if (!port.IsOk)
    {
        Write($"驱动不可用：{port.Error}");
        return 3;
    }

    using InpOutClient client = port.Value;
    EcController ec = new(new InpOutPortIo(client), new SystemClock());

    Result<Unit> init = ec.Initialize();
    if (!init.IsOk)
    {
        Write($"EC 初始化失败：{init.Error}");
        return 3;
    }

    Write($"当前      {Describe(ec)}");
    Result<Unit> restore = ec.RestoreAuto();
    Write(restore.IsOk ? "已发送 D5/10，观察 30s" : $"恢复失败：{restore.Error}");

    for (int i = 1; i <= 10; i++)
    {
        Thread.Sleep(TimeSpan.FromSeconds(3));
        Write($"+{i * 3,2}s     {Describe(ec)}");
    }

    return restore.IsOk ? 0 : 4;
}

int WriteTest(int rawValue, int holdSeconds, bool confirmed)
{
    fileLines = new List<string>();

    if (rawValue < 30 || rawValue > 193)
    {
        Write($"raw 必须在 30–193（首次写入测试不允许 15/关闭）：{rawValue}");
        return 64;
    }

    if (holdSeconds < 1 || holdSeconds > 30)
    {
        Write($"--seconds 必须在 1–30：{holdSeconds}");
        return 64;
    }

    if (!confirmed)
    {
        Write($"[dry-run] 计划：写 raw {rawValue}，保持 {holdSeconds}s，然后 D5/10 恢复自动。");
        Write("确认后加 --yes 执行。");
        return 0;
    }

    Result<InpOutClient> port = InpOutClient.Open();
    if (!port.IsOk)
    {
        Write($"驱动不可用：{port.Error}");
        return 3;
    }

    using InpOutClient client = port.Value;
    EcController ec = new(new InpOutPortIo(client), new SystemClock());

    Result<Unit> init = ec.Initialize();
    if (!init.IsOk)
    {
        Write($"EC 初始化失败：{init.Error}");
        return 3;
    }

    Write($"写入前    {Describe(ec)}");

    bool restored = false;
    try
    {
        Result<Unit> write = ec.SetDutyRaw(rawValue);
        if (!write.IsOk)
        {
            Write($"写入失败：{write.Error}");
            return 4;
        }

        Write($"已写 raw {rawValue}，保持 {holdSeconds}s ...");
        Thread.Sleep(TimeSpan.FromSeconds(holdSeconds));
        Write($"写入中    {Describe(ec)}");
    }
    finally
    {
        Result<Unit> restore = ec.RestoreAuto();
        restored = restore.IsOk;
        Write(restore.IsOk ? "已恢复自动（D5/10）" : $"恢复自动失败：{restore.Error}");
    }

    Thread.Sleep(TimeSpan.FromSeconds(2));
    Write($"恢复后+2s {Describe(ec)}");
    Thread.Sleep(TimeSpan.FromSeconds(6));
    Write($"恢复后+8s {Describe(ec)}");

    return restored ? 0 : 4;
}

string Describe(EcController ec)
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

int Doctor(bool asJson)
{
    fileLines = new List<string>();

    Result<InpOutClient> port = InpOutClient.Open();
    if (!port.IsOk)
    {
        Write($"驱动不可用：{port.Error}");
        return 3;
    }

    using InpOutClient client = port.Value;

    Result<CpuTemperatureSource> temperature = CpuTemperatureSource.Create();
    if (!temperature.IsOk)
    {
        Write($"温度源不可用：{temperature.Error}");
        return 3;
    }

    using CpuTemperatureSource source = temperature.Value;

    SystemClock clock = new();
    EcFanReader fans = new(new InpOutPortIo(client), clock);
    using ControlEngine engine = new(source, fans, clock, NullLog.Instance, TimeSpan.FromMilliseconds(500));

    Result<Unit> started = engine.Start();
    if (!started.IsOk)
    {
        Write($"启动失败：{started.Error}");
        return 3;
    }

    Thread.Sleep(1200);
    SystemSnapshot snapshot = engine.Snapshot;
    engine.Stop();

    if (asJson)
    {
        Write(JsonSerializer.Serialize(snapshot, new JsonSerializerOptions { WriteIndented = true }));
    }
    else
    {
        Write($"时间      {snapshot.Timestamp.ToLocalTime():yyyy-MM-dd HH:mm:ss}");
        Write($"状态      {snapshot.State}");
        Write($"CPU 温度  {(snapshot.CpuCelsius is { } c ? $"{c:0.0} °C" : "-")}");
        Write($"风扇 0    {(snapshot.Fan0Rpm is { } f0 ? $"{f0} RPM" : "-")}");
        Write($"风扇 1    {(snapshot.Fan1Rpm is { } f1 ? $"{f1} RPM" : "-")}");
        Write($"EC 模式   {(snapshot.EcMode is { } m ? $"0x{m:X2}" : "-")}");
        if (snapshot.Message is not null)
        {
            Write($"消息      {snapshot.Message}");
        }
    }

    return snapshot.IsHealthy ? 0 : 4;
}
