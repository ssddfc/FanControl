using FanControl.Abstractions;
using FanControl.Domain;
using FanControl.Drivers;
using FanControl.Drivers.Config;
using FanControl.Drivers.Ec;
using FanControl.Engine;
using FanControl.Host;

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

        bool ok = profile.TryCreateTarget(out ITargetRpmSource? target, out string? targetError);

        if (!ok || target is null)
        {
            output.Write($"方案 {profileId} 的控制目标无效：{targetError}");
            return 3;
        }

        ControlTuning tuning = new(
            config.Control.MinRpm,
            config.Control.MaxRpmFan0,
            config.Control.MaxRpmFan1,
            config.Control.DeadbandRpm);

        int duration = Math.Max(1, options.Duration);
        string targetText = profile.Kind == ProfileKinds.Fixed
            ? $"固定 {profile.FixedRpm} RPM"
            : $"曲线 {profile.Curve.Count} 点";
        output.Write($"方案 {profile.Name}（{profile.Id}）  {targetText}  时长 {duration}s");
        output.Write($"控制  下限 {tuning.MinRpm} RPM  上限 {tuning.MaxFan0Rpm}/{tuning.MaxFan1Rpm}  限速 {config.Control.RampRpmPerSecond} RPM/s  死区 {tuning.DeadbandRpm}");

        if (!options.Confirmed)
        {
            output.Write("[dry-run] 加 --yes 执行闭环控制；退出时 D5/10 恢复自动。");
            return 0;
        }

        Result<FanRuntime> created = FanRuntime.Start(target, config.Control);
        if (!created.IsOk)
        {
            output.Write($"启动失败：{created.Error}");
            return 3;
        }

        using FanRuntime runtime = created.Value;
        SystemSnapshot last = runtime.Snapshot;
        try
        {
            for (int i = 1; i <= duration; i++)
            {
                Thread.Sleep(TimeSpan.FromSeconds(1));
                SystemSnapshot snapshot = runtime.Snapshot;
                output.Write(
                    $"t+{i,3}s  {snapshot.State,-10} 温度 {(snapshot.CpuCelsius is { } c ? $"{c:0.0}" : "-"),5} °C  " +
                    $"目标 {(snapshot.TargetFan0Rpm?.ToString() ?? "-"),6}  实测 {(snapshot.Fan0Rpm?.ToString() ?? "-"),6} RPM");
            }
        }
        finally
        {
            last = runtime.Snapshot;
        }

        output.Write($"已停止并恢复自动；停止前实测 {last.Fan0Rpm?.ToString() ?? "-"} RPM");
        return 0;
    }
}
