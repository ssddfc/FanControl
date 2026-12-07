using System.Text;
using System.Text.Json;
using FanControl.Abstractions;
using FanControl.Drivers;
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
    return 64;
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
