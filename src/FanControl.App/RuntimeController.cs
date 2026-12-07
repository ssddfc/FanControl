using FanControl.Abstractions;
using FanControl.Domain;
using FanControl.Drivers.Config;
using FanControl.Drivers.Logging;
using FanControl.Host;

namespace FanControl.App;

/// <summary>托盘进程的运行时：加载配置、起停 FanRuntime、切换方案。</summary>
internal sealed class RuntimeController : IDisposable
{
    private FanRuntime? _runtime;
    private readonly JsonConfigStore _store = new(JsonConfigStore.DefaultPath);

    public RuntimeController(AppConfig config) => Config = config;

    public AppConfig Config { get; private set; }

    public string Status { get; private set; } = "未启动";

    public string? ActiveProfile { get; private set; }

    public SystemSnapshot Snapshot => _runtime?.Snapshot
        ?? new SystemSnapshot(DateTimeOffset.Now, null, null, null, null, EngineState.Stopped, Status);

    public bool StartProfile(string profileId)
    {
        StopEngine();

        FanProfileConfig? profile = Config.Profiles.FirstOrDefault(p => p.Id == profileId) ?? Config.Profiles.FirstOrDefault();
        if (profile is null)
        {
            Status = "没有可用的风扇方案";
            return false;
        }

        if (!profile.TryCreateCurve(out FanCurve? curve, out string? curveError) || curve is null)
        {
            Status = $"曲线无效：{curveError}";
            return false;
        }

        Result<FanRuntime> created = FanRuntime.Start(curve, Config.Control);
        if (!created.IsOk)
        {
            Status = created.Error!.Message;
            return false;
        }

        _runtime = created.Value;
        ActiveProfile = profile.Id;
        Status = $"运行中：{profile.Name}";
        PersistActive(profile.Id);
        FileLog.Info("control", "启动方案 " + profile.Id);
        return true;
    }

    public void RestoreAuto()
    {
        StopEngine();
        Status = "已恢复自动";
        FileLog.Info("control", "恢复固件自动");
    }

    /// <summary>系统唤醒后重新握手并重放当前方案。</summary>
    public void Reapply()
    {
        if (ActiveProfile is { } id)
        {
            FileLog.Info("power", "唤醒后重放方案 " + id);
            StartProfile(id);
        }
    }

    private void PersistActive(string profileId)
    {
        if (Config.ActiveProfile == profileId)
        {
            return;
        }

        try
        {
            AppConfig updated = Config with { ActiveProfile = profileId };
            if (_store.Save(updated).IsOk)
            {
                Config = updated;
                FileLog.Info("config", "记住激活方案 " + profileId);
            }
        }
        catch
        {
            // 持久化失败不影响运行
        }
    }

    public void StopEngine()
    {
        _runtime?.Dispose();
        _runtime = null;
        ActiveProfile = null;
    }

    public void Dispose() => StopEngine();
}
