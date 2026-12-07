using System.Diagnostics;
using System.Text;
using System.Text.Json;
using FanControl.Abstractions;
using FanControl.Cli;
using FanControl.Drivers;
using FanControl.Drivers.Audio;
using FanControl.Drivers.Ec;
using FanControl.Domain;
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

if (outPath is not null)
{
    fileLines = new List<string>();
}

int raw = 120;
int seconds = 4;
int rpmTarget = 4000;
int duration = 120;
int micDevice = 0;
int stallFrom = 3000;
int stallTo = 600;
int stallStep = 200;
int stallHold = 5;
int burstSeconds = 2;
int intervalSeconds = 10;
bool listDevices = args.Contains("--list");
string csvPath = string.Empty;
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

    if (args[i] == "--duration" && int.TryParse(args[i + 1], out int parsedDuration))
    {
        duration = parsedDuration;
    }

    if (args[i] == "--csv")
    {
        csvPath = args[i + 1];
    }

    if (args[i] == "--device" && int.TryParse(args[i + 1], out int parsedDevice))
    {
        micDevice = parsedDevice;
    }

    if (args[i] == "--from" && int.TryParse(args[i + 1], out int parsedFrom))
    {
        stallFrom = parsedFrom;
    }

    if (args[i] == "--to" && int.TryParse(args[i + 1], out int parsedTo))
    {
        stallTo = parsedTo;
    }

    if (args[i] == "--step" && int.TryParse(args[i + 1], out int parsedStep))
    {
        stallStep = parsedStep;
    }

    if (args[i] == "--hold" && int.TryParse(args[i + 1], out int parsedHold))
    {
        stallHold = parsedHold;
    }

    if (args[i] == "--burst" && int.TryParse(args[i + 1], out int parsedBurst))
    {
        burstSeconds = parsedBurst;
    }

    if (args[i] == "--interval" && int.TryParse(args[i + 1], out int parsedInterval))
    {
        intervalSeconds = parsedInterval;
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
    "target" => TargetTest(rpmTarget, seconds, confirmed),
    "control" => ControlTest(duration, confirmed),
    "mic" => MicTest(micDevice, seconds, listDevices),
    "stall" => AcousticTests.Stall(Write, micDevice, stallFrom, stallTo, stallStep, stallHold, confirmed),
    "pulse" => AcousticTests.Pulse(Write, duration, burstSeconds, intervalSeconds, micDevice, confirmed),
    "loadtest" => LoadTest(duration, confirmed),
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
    Console.WriteLine("  fanctl loadtest [--duration 120] [--csv <文件>] [--yes] [--out <文件>]");
    Console.WriteLine("      满核负载 + 自动模式下监测功耗/温度/转速，输出 CSV 与峰值");
    Console.WriteLine("  fanctl target --rpm 9000 [--seconds N] [--yes] [--out <文件>]");
    Console.WriteLine("      按 7163/6933 硬上限限幅后下发目标转速，验证不会超峰");
    Console.WriteLine("  fanctl control [--duration N] [--yes] [--out <文件>]");
    Console.WriteLine("      闭环控制：温度 → 曲线 → 限幅 → 限速 → D7/D8，观察跟踪后恢复自动");
    Console.WriteLine("  fanctl mic --list | --device N [--seconds N]   麦克风设备列表/电平（dBFS）");
    Console.WriteLine("  fanctl stall --from 3000 --to 600 --step 200 --hold 5 [--device N] [--yes]");
    Console.WriteLine("      逐档降速，声学+转速判定最低不停转速与停转阈值");
    Console.WriteLine("  fanctl pulse [--duration 40] [--burst 2] [--interval 10] [--yes]");
    Console.WriteLine("      闭环下注入瞬时负载，检测转速“冲高后骤降”的脉冲");
    return 64;
}

int MicTest(int deviceIndex, int seconds, bool list)
{
    fileLines = new List<string>();

    IReadOnlyList<AudioDevice> devices = AudioCapture.Enumerate();
    if (list || devices.Count == 0)
    {
        Write($"输入设备 {devices.Count} 个：");
        foreach (AudioDevice device in devices)
        {
            Write($"  [{device.Index}] {device.Name}  声道 {device.Channels}");
        }

        return devices.Count > 0 ? 0 : 3;
    }

    if (deviceIndex < 0 || deviceIndex >= devices.Count)
    {
        Write($"--device 超出范围 0–{devices.Count - 1}");
        return 64;
    }

    Result<AudioCapture> opened = AudioCapture.Open(deviceIndex);
    if (!opened.IsOk)
    {
        Write($"打开失败：{opened.Error}");
        return 3;
    }

    using AudioCapture capture = opened.Value;
    Write($"设备 [{deviceIndex}] {devices[deviceIndex].Name}  采样率 {capture.SampleRate} Hz");
    Write("dBFS：-120 为静音，-20 以上很响");

    double min = 0;
    double max = -120;
    double sum = 0;
    int samples = 0;

    for (int i = 0; i < seconds * 5; i++)
    {
        Thread.Sleep(200);
        double db = capture.LastDb;
        min = Math.Min(min, db);
        max = Math.Max(max, db);
        sum += db;
        samples++;

        int bar = (int)Math.Clamp((db + 80) / 60 * 40, 0, 40);
        Write($"  {i * 0.2,5:0.0}s {db,7:0.0} dB  {new string('#', bar)}");
    }

    Write(string.Empty);
    Write($"平均 {sum / Math.Max(1, samples):0.0} dB   最小 {min:0.0} dB   最大 {max:0.0} dB");
    return 0;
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

int TargetTest(int rpm, int holdSeconds, bool confirmed)
{
    fileLines = new List<string>();

    if (rpm is < 0 or > 20_000)
    {
        Write($"--rpm 必须在 0–20000：{rpm}");
        return 64;
    }

    int fan0Target = FanLimits.Clamp(0, rpm);
    int fan1Target = FanLimits.Clamp(1, rpm);

    if (!confirmed)
    {
        Write($"[dry-run] 请求 {rpm} RPM → 限幅后 风扇0 {fan0Target} / 风扇1 {fan1Target}");
        Write($"硬上限：风扇0 {FanLimits.MaxFan0Rpm} / 风扇1 {FanLimits.MaxFan1Rpm}。加 --yes 执行。");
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
    Write($"请求      {rpm} RPM → 风扇0 {fan0Target} / 风扇1 {fan1Target}");

    int max0 = 0;
    int max1 = 0;

    try
    {
        Result<Unit> fan0 = ec.SetTargetRpm(0, fan0Target);
        Result<Unit> fan1 = ec.SetTargetRpm(1, fan1Target);
        if (!fan0.IsOk || !fan1.IsOk)
        {
            Write($"设定目标失败：{(fan0.IsOk ? fan1.Error : fan0.Error)}");
            return 4;
        }

        for (int i = 1; i <= holdSeconds; i++)
        {
            Thread.Sleep(TimeSpan.FromSeconds(1));
            Result<(byte Low, byte High)> b0 = ec.ReadRpmBytes(0);
            Result<(byte Low, byte High)> b1 = ec.ReadRpmBytes(1);
            int rpm0 = b0.IsOk ? b0.Value.Low + (256 * b0.Value.High) : 0;
            int rpm1 = b1.IsOk ? b1.Value.Low + (256 * b1.Value.High) : 0;
            max0 = Math.Max(max0, rpm0);
            max1 = Math.Max(max1, rpm1);
            Write($"  t+{i}s  风扇0 {rpm0,5} RPM  风扇1 {rpm1,5} RPM");
        }
    }
    finally
    {
        Result<Unit> restore = ec.RestoreAuto();
        Write(restore.IsOk ? "已恢复自动（D5/10）" : $"恢复自动失败：{restore.Error}");
    }

    Thread.Sleep(TimeSpan.FromSeconds(2));
    Write($"恢复后    {Describe(ec)}");
    Write(string.Empty);
    Write($"实测峰值  风扇0 {max0} / 风扇1 {max1}");
    Write($"硬上限    风扇0 {FanLimits.MaxFan0Rpm} / 风扇1 {FanLimits.MaxFan1Rpm}");

    bool withinLimits = max0 <= FanLimits.MaxFan0Rpm + 50 && max1 <= FanLimits.MaxFan1Rpm + 50;
    return withinLimits ? 0 : 4;
}

int ControlTest(int seconds, bool confirmed)
{
    fileLines = new List<string>();

    if (seconds is < 5 or > 600)
    {
        Write($"--duration 必须在 5–600：{seconds}");
        return 64;
    }

    if (!confirmed)
    {
        Write($"[dry-run] 闭环控制 {seconds}s：温度 → 曲线 → 限幅(7163/6933) → 限速(800 RPM/s) → D7/D8，退出时恢复自动。");
        Write("加 --yes 执行。");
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
        Write($"曲线无效：{curveError}");
        return 3;
    }

    Result<CpuTemperatureSource> temperature = CpuTemperatureSource.Create();
    if (!temperature.IsOk)
    {
        Write($"温度源不可用：{temperature.Error}");
        return 3;
    }

    using CpuTemperatureSource source = temperature.Value;

    Result<InpOutClient> port = InpOutClient.Open();
    if (!port.IsOk)
    {
        Write($"驱动不可用：{port.Error}");
        return 3;
    }

    using InpOutClient client = port.Value;
    SystemClock clock = new();
    EcFanReader fans = new(new InpOutPortIo(client), clock);
    using ControlEngine engine = new(source, fans, clock, NullLog.Instance, TimeSpan.FromSeconds(1), curve);

    Result<Unit> started = engine.Start();
    if (!started.IsOk)
    {
        Write($"启动失败：{started.Error}");
        return 3;
    }

    SystemSnapshot last = engine.Snapshot;
    try
    {
        for (int i = 1; i <= seconds; i++)
        {
            Thread.Sleep(TimeSpan.FromSeconds(1));
            SystemSnapshot snapshot = engine.Snapshot;
            string target = snapshot.TargetFan0Rpm is { } t ? $"{t} RPM" : "-";
            string rpm = snapshot.Fan0Rpm is { } r ? $"{r} RPM" : "-";
            Write($"t+{i,2}s  {snapshot.State,-10} 温度 {(snapshot.CpuCelsius is { } c ? $"{c:0.0}" : "-"),5} °C  目标 {target,9}  实测 {rpm,9}");
        }
    }
    finally
    {
        last = engine.Snapshot;
        engine.Stop();
    }

    Thread.Sleep(TimeSpan.FromSeconds(2));
    Write($"已停止并恢复自动；停止前实测 {last.Fan0Rpm?.ToString() ?? "-"} RPM");
    return 0;
}

int LoadTest(int durationSeconds, bool confirmedLoad)
{
    fileLines = new List<string>();

    if (durationSeconds is < 10 or > 600)
    {
        Write($"--duration 必须在 10–600：{durationSeconds}");
        return 64;
    }

    if (!confirmedLoad)
    {
        Write($"[dry-run] 满核负载 {durationSeconds}s，只读监测功耗/温度/转速，EC 保持自动。加 --yes 执行。");
        return 0;
    }

    Result<MsrTelemetry> telemetryResult = MsrTelemetry.Create(new SystemClock());
    if (!telemetryResult.IsOk)
    {
        Write($"MSR 不可用：{telemetryResult.Error}");
        return 3;
    }

    using MsrTelemetry telemetry = telemetryResult.Value;

    Result<InpOutClient> port = InpOutClient.Open();
    if (!port.IsOk)
    {
        Write($"驱动不可用：{port.Error}");
        return 3;
    }

    using InpOutClient client = port.Value;
    SystemClock clock = new();
    EcController ec = new(new InpOutPortIo(client), clock);

    Result<Unit> init = ec.Initialize();
    if (!init.IsOk)
    {
        Write($"EC 初始化失败：{init.Error}");
        return 3;
    }

    Result<Unit> auto = ec.RestoreAuto();
    Write(auto.IsOk ? "EC 自动模式已确认（D5/10）" : $"恢复自动失败：{auto.Error}");

    Result<PowerLimitState> limits = telemetry.ReadPowerLimits();
    if (limits.IsOk)
    {
        Write($"PL1 {limits.Value.Pl1Watts:0.#} W   PL2 {limits.Value.Pl2Watts:0.#} W   时间窗 {limits.Value.DurationSeconds:0.#} s");
    }

    string csv = string.IsNullOrEmpty(csvPath)
        ? Path.Combine(Path.GetTempPath(), $"fancontrol-load-{DateTime.Now:yyyyMMdd-HHmmss}.csv")
        : csvPath;

    string? csvDirectory = Path.GetDirectoryName(csv);
    if (!string.IsNullOrEmpty(csvDirectory))
    {
        Directory.CreateDirectory(csvDirectory);
    }

    using CancellationTokenSource cts = new();
    List<Thread> workers = new();
    for (int i = 0; i < Environment.ProcessorCount; i++)
    {
        Thread worker = new(() =>
        {
            double x = 1.0;
            while (!cts.IsCancellationRequested)
            {
                x = Math.Sqrt(x + 1.0001);
            }
        })
        {
            IsBackground = true,
            Name = $"load-{i}",
        };
        worker.Start();
        workers.Add(worker);
    }

    Write($"开始满核负载：{durationSeconds}s，线程 {workers.Count} ...");

    List<(double T, double Watts, double Celsius, int Rpm0, int Rpm1)> samples = new();
    using (StreamWriter writer = new(csv, false, new UTF8Encoding(false)))
    {
        writer.WriteLine("t_s,power_w,temp_c,rpm0,rpm1,pl1_w,pl2_w");
        Stopwatch watch = Stopwatch.StartNew();
        DateTimeOffset start = clock.Now;

        while (watch.Elapsed.TotalSeconds < durationSeconds)
        {
            Thread.Sleep(500);
            double t = (clock.Now - start).TotalSeconds;

            Result<double> power = telemetry.ReadPackagePowerWatts();
            double watts = power.IsOk && power.Value > 0 ? power.Value : -1;

            Result<double> temperature = telemetry.ReadCpuCelsius();
            double celsius = temperature.IsOk ? temperature.Value : -1;

            Result<(byte Low, byte High)> fan0 = ec.ReadRpmBytes(0);
            Result<(byte Low, byte High)> fan1 = ec.ReadRpmBytes(1);
            int rpm0 = fan0.IsOk ? fan0.Value.Low + (256 * fan0.Value.High) : -1;
            int rpm1 = fan1.IsOk ? fan1.Value.Low + (256 * fan1.Value.High) : -1;

            double pl1 = limits.IsOk ? limits.Value.Pl1Watts : -1;
            double pl2 = limits.IsOk ? limits.Value.Pl2Watts : -1;
            writer.WriteLine($"{t:0.0},{watts:0.0},{celsius:0.0},{rpm0},{rpm1},{pl1:0.0},{pl2:0.0}");
            samples.Add((t, watts, celsius, rpm0, rpm1));

            if (samples.Count % 10 == 0)
            {
                Write($"t={t,5:0}s  {watts,6:0.0} W  {celsius,5:0.0} °C  {rpm0,5} / {rpm1,5} RPM");
            }
        }
    }

    cts.Cancel();
    foreach (Thread worker in workers)
    {
        worker.Join(TimeSpan.FromSeconds(2));
    }

    Write("负载结束，观察 10s 回落 ...");
    for (int i = 0; i < 20; i++)
    {
        Thread.Sleep(500);
        Result<double> power = telemetry.ReadPackagePowerWatts();
        Result<double> temperature = telemetry.ReadCpuCelsius();
        Result<(byte Low, byte High)> fan0 = ec.ReadRpmBytes(0);
        Result<(byte Low, byte High)> fan1 = ec.ReadRpmBytes(1);
        int rpm0 = fan0.IsOk ? fan0.Value.Low + (256 * fan0.Value.High) : -1;
        int rpm1 = fan1.IsOk ? fan1.Value.Low + (256 * fan1.Value.High) : -1;
        double watts = power.IsOk ? power.Value : -1;
        double celsius = temperature.IsOk ? temperature.Value : -1;
        samples.Add((durationSeconds + ((i + 1) * 0.5), watts, celsius, rpm0, rpm1));
    }

    List<(double T, double Watts, double Celsius, int Rpm0, int Rpm1)> loadWindow = samples
        .Where(s => s.T <= durationSeconds && s.Watts > 0)
        .ToList();

    double maxWatts = loadWindow.Count > 0 ? loadWindow.Max(s => s.Watts) : 0;
    double avgLast30 = loadWindow.Where(s => s.T > durationSeconds - 30).Select(s => s.Watts).DefaultIfEmpty(0).Average();
    double maxCelsius = samples.Count > 0 ? samples.Max(s => s.Celsius) : 0;
    int maxRpm = samples.Count > 0 ? samples.Max(s => Math.Max(s.Rpm0, s.Rpm1)) : 0;

    Write(string.Empty);
    Write($"最高功耗    {maxWatts:0.0} W");
    Write($"末 30s 均值 {avgLast30:0.0} W");
    Write($"最高温度    {maxCelsius:0.0} °C");
    Write($"最高转速    {maxRpm} RPM");
    Write($"CSV         {csv}");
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
