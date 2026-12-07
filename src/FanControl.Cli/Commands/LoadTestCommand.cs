using System.Diagnostics;
using System.Text;
using FanControl.Abstractions;
using FanControl.Domain;
using FanControl.Drivers;
using FanControl.Drivers.Ec;

namespace FanControl.Cli.Commands;

/// <summary>满核负载 + 自动模式监测，输出 CSV 与峰值统计。</summary>
internal static class LoadTestCommand
{
    private const int CooldownSamples = 20;
    private const int SampleIntervalMs = 500;

    public static int LoadTest(int durationSeconds, string csvPath, bool confirmed, CliReporter output)
    {
        if (durationSeconds is < 10 or > 600)
        {
            output.Write($"--duration 必须在 10–600：{durationSeconds}");
            return 64;
        }

        if (!confirmed)
        {
            output.Write($"[dry-run] 满核负载 {durationSeconds}s，只读监测功耗/温度/转速，EC 保持自动。加 --yes 执行。");
            return 0;
        }

        Result<MsrTelemetry> telemetryResult = MsrTelemetry.Create(new SystemClock());
        if (!telemetryResult.IsOk)
        {
            output.Write($"MSR 不可用：{telemetryResult.Error}");
            return 3;
        }

        using MsrTelemetry telemetry = telemetryResult.Value;

        Result<InpOutClient> port = InpOutClient.Open();
        if (!port.IsOk)
        {
            output.Write($"驱动不可用：{port.Error}");
            return 3;
        }

        using InpOutClient client = port.Value;
        SystemClock clock = new();
        EcController ec = new(new InpOutPortIo(client), clock);

        Result<Unit> init = ec.Initialize();
        if (!init.IsOk)
        {
            output.Write($"EC 初始化失败：{init.Error}");
            return 3;
        }

        Result<Unit> auto = ec.RestoreAuto();
        output.Write(auto.IsOk ? "EC 自动模式已确认（D5/10）" : $"恢复自动失败：{auto.Error}");

        Result<PowerLimitState> limits = telemetry.ReadPowerLimits();
        if (limits.IsOk)
        {
            output.Write($"PL1 {limits.Value.Pl1Watts:0.#} W   PL2 {limits.Value.Pl2Watts:0.#} W   时间窗 {limits.Value.DurationSeconds:0.#} s");
        }

        string csv = ResolveCsvPath(csvPath);
        RunLoad(durationSeconds, csv, telemetry, ec, clock, limits, output);
        return 0;
    }

    private static string ResolveCsvPath(string csvPath)
    {
        string csv = string.IsNullOrEmpty(csvPath)
            ? Path.Combine(Path.GetTempPath(), $"fancontrol-load-{DateTime.Now:yyyyMMdd-HHmmss}.csv")
            : csvPath;

        string? csvDirectory = Path.GetDirectoryName(csv);
        if (!string.IsNullOrEmpty(csvDirectory))
        {
            Directory.CreateDirectory(csvDirectory);
        }

        return csv;
    }

    private static void RunLoad(
        int durationSeconds,
        string csv,
        MsrTelemetry telemetry,
        EcController ec,
        SystemClock clock,
        Result<PowerLimitState> limits,
        CliReporter output)
    {
        using CancellationTokenSource cts = new();
        List<Thread> workers = StartWorkers(cts);

        output.Write($"开始满核负载：{durationSeconds}s，线程 {workers.Count} ...");

        List<(double T, double Watts, double Celsius, int Rpm0, int Rpm1)> samples =
            CollectLoadSamples(durationSeconds, csv, telemetry, ec, clock, limits, output);

        StopWorkers(cts, workers);
        output.Write("负载结束，观察 10s 回落 ...");
        CollectCooldownSamples(durationSeconds, telemetry, ec, samples);
        Report(durationSeconds, csv, samples, output);
    }

    private static List<Thread> StartWorkers(CancellationTokenSource cts)
    {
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

        return workers;
    }

    private static void StopWorkers(CancellationTokenSource cts, List<Thread> workers)
    {
        cts.Cancel();
        foreach (Thread worker in workers)
        {
            worker.Join(TimeSpan.FromSeconds(2));
        }
    }

    private static List<(double T, double Watts, double Celsius, int Rpm0, int Rpm1)> CollectLoadSamples(
        int durationSeconds,
        string csv,
        MsrTelemetry telemetry,
        EcController ec,
        SystemClock clock,
        Result<PowerLimitState> limits,
        CliReporter output)
    {
        List<(double T, double Watts, double Celsius, int Rpm0, int Rpm1)> samples = new();
        using StreamWriter writer = new(csv, false, new UTF8Encoding(false));
        writer.WriteLine("t_s,power_w,temp_c,rpm0,rpm1,pl1_w,pl2_w");
        Stopwatch watch = Stopwatch.StartNew();
        DateTimeOffset start = clock.Now;

        while (watch.Elapsed.TotalSeconds < durationSeconds)
        {
            Thread.Sleep(SampleIntervalMs);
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
                output.Write($"t={t,5:0}s  {watts,6:0.0} W  {celsius,5:0.0} °C  {rpm0,5} / {rpm1,5} RPM");
            }
        }

        return samples;
    }

    private static void CollectCooldownSamples(
        int durationSeconds,
        MsrTelemetry telemetry,
        EcController ec,
        List<(double T, double Watts, double Celsius, int Rpm0, int Rpm1)> samples)
    {
        for (int i = 0; i < CooldownSamples; i++)
        {
            Thread.Sleep(SampleIntervalMs);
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
    }

    private static void Report(
        int durationSeconds,
        string csv,
        List<(double T, double Watts, double Celsius, int Rpm0, int Rpm1)> samples,
        CliReporter output)
    {
        List<(double T, double Watts, double Celsius, int Rpm0, int Rpm1)> loadWindow = samples
            .Where(s => s.T <= durationSeconds && s.Watts > 0)
            .ToList();

        double maxWatts = loadWindow.Count > 0 ? loadWindow.Max(s => s.Watts) : 0;
        double avgLast30 = loadWindow.Where(s => s.T > durationSeconds - 30).Select(s => s.Watts).DefaultIfEmpty(0).Average();
        double maxCelsius = samples.Count > 0 ? samples.Max(s => s.Celsius) : 0;
        int maxRpm = samples.Count > 0 ? samples.Max(s => Math.Max(s.Rpm0, s.Rpm1)) : 0;

        output.Write(string.Empty);
        output.Write($"最高功耗    {maxWatts:0.0} W");
        output.Write($"末 30s 均值 {avgLast30:0.0} W");
        output.Write($"最高温度    {maxCelsius:0.0} °C");
        output.Write($"最高转速    {maxRpm} RPM");
        output.Write($"CSV         {csv}");
    }
}
