using FanControl.Abstractions;
using FanControl.Domain;
using FanControl.Drivers;
using FanControl.Drivers.Config;
using FanControl.Drivers.Ec;
using FanControl.Engine;

namespace FanControl.Cli.Commands;

/// <summary>从配置读取方案并运行闭环控制；退出时恢复自动。</summary>
internal static class ApplyCommand
{
    public static int Run(CliOptions options, CliReporter output)
    {
        JsonConfigStore store = new(JsonConfigStore.DefaultPath);
        ConfigLoadResult loaded = store.Load();
        if (loaded.Warning is not null)
        {
            output.Write($"[警告] {loaded.Warning}");
        }

        AppConfig config = loaded.Config;
        string profileId = string.IsNullOrWhiteSpace(options.Profile) ? config.ActiveProfile : options.Profile;
        FanProfileConfig? profile = config.Profiles.FirstOrDefault(p => p.Id == profileId);
        if (profile is null)
        {
            output.Write($"找不到方案：{profileId}（可用：{string.Join(", ", config.Profiles.Select(p => p.Id))}）");
            return 3;
        }

        bool ok = FanCurve.TryCreate(
            profile.Curve.Select(p => new FanCurvePoint(p.Celsius, p.Rpm)),
            out FanCurve? curve,
            out string? curveError);

        if (!ok || curve is null)
        {
            output.Write($"方案 {profileId} 的曲线无效：{curveError}");
            return 3;
        }

        ControlTuning tuning = new(
            config.Control.MinRpm,
            config.Control.MaxRpmFan0,
            config.Control.MaxRpmFan1,
            config.Control.DeadbandRpm);

        int duration = Math.Max(1, options.Duration);
        output.Write($"方案 {profile.Name}（{profile.Id}）  曲线 {profile.Curve.Count} 点  时长 {duration}s");
        output.Write($"控制  下限 {tuning.MinRpm} RPM  上限 {tuning.MaxFan0Rpm}/{tuning.MaxFan1Rpm}  限速 {config.Control.RampRpmPerSecond} RPM/s  死区 {tuning.DeadbandRpm}");

        if (!options.Confirmed)
        {
            output.Write("[dry-run] 加 --yes 执行闭环控制；退出时 D5/10 恢复自动。");
            return 0;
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
        using ControlEngine engine = new(
            source,
            fans,
            clock,
            NullLog.Instance,
            TimeSpan.FromMilliseconds(config.Control.TickMs),
            curve,
            config.Control.RampRpmPerSecond,
            tuning);

        Result<Unit> started = engine.Start();
        if (!started.IsOk)
        {
            output.Write($"启动失败：{started.Error}");
            return 3;
        }

        SystemSnapshot last = engine.Snapshot;
        try
        {
            for (int i = 1; i <= duration; i++)
            {
                Thread.Sleep(TimeSpan.FromSeconds(1));
                SystemSnapshot snapshot = engine.Snapshot;
                output.Write(
                    $"t+{i,3}s  {snapshot.State,-10} 温度 {(snapshot.CpuCelsius is { } c ? $"{c:0.0}" : "-"),5} °C  " +
                    $"目标 {(snapshot.TargetFan0Rpm?.ToString() ?? "-"),6}  实测 {(snapshot.Fan0Rpm?.ToString() ?? "-"),6} RPM");
            }
        }
        finally
        {
            last = engine.Snapshot;
            engine.Stop();
        }

        output.Write($"已停止并恢复自动；停止前实测 {last.Fan0Rpm?.ToString() ?? "-"} RPM");
        return 0;
    }
}
