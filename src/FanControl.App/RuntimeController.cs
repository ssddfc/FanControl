using FanControl.Abstractions;
using FanControl.Domain;
using FanControl.Drivers;
using FanControl.Drivers.Config;
using FanControl.Drivers.Logging;
using FanControl.Engine;
using FanControl.Host;

namespace FanControl.App;

/// <summary>
/// 托盘进程的运行时：配置、风扇闭环引擎与 PL 漂移看门狗的生命周期。
/// 硬件写入只发生在这里（Engine 线程 / 看门狗线程），UI 只读状态。
/// </summary>
internal sealed class RuntimeController : IDisposable
{
    private FanRuntime? _runtime;
    private MsrPowerLimit? _powerLimit;
    private PowerLimitWatchdog? _watchdog;
    private string? _powerLimitMessage;
    private readonly JsonConfigStore _store;
    private readonly bool _persistActive;

    public RuntimeController(AppConfig config, string? configPath = null, bool persistActive = true)
    {
        Config = config;
        _persistActive = persistActive;
        _store = new JsonConfigStore(configPath ?? JsonConfigStore.DefaultPath);
    }

    public AppConfig Config { get; private set; }

    /// <summary>方案列表或默认方案变化时触发；托盘据此重建菜单。</summary>
    public event Action? ConfigChanged;

    public string Status { get; private set; } = "未启动";

    public string? ActiveProfile { get; private set; }

    public SystemSnapshot Snapshot => _runtime?.Snapshot
        ?? new SystemSnapshot(DateTimeOffset.Now, null, null, null, null, EngineState.Stopped, Status);

    public PowerLimitWatchdogStatus PowerLimitStatus
    {
        get
        {
            if (_watchdog is not null)
            {
                return _watchdog.Status;
            }

            string message = _powerLimitMessage
                ?? (Config.PowerLimit.Locked ? "已锁定，但看门狗未运行" : "未锁定");
            return new PowerLimitWatchdogStatus(false, null, null, null, null, 0, 0, message);
        }
    }

    /// <summary>同步内存配置（保存成功后由 UI/CLI 调用），并通知托盘刷新。</summary>
    public void SetConfig(AppConfig config)
    {
        Config = config;
        ConfigChanged?.Invoke();
    }

    public bool StartProfile(string profileId)
    {
        StopEngine();

        FanProfileConfig? profile = Config.Profiles.FirstOrDefault(p => p.Id == profileId)
            ?? Config.Profiles.FirstOrDefault();
        if (profile is null)
        {
            Status = "没有可用的风扇方案";
            return false;
        }

        if (!profile.TryCreateTarget(out ITargetRpmSource? target, out string? targetError) || target is null)
        {
            Status = $"控制目标无效：{targetError}";
            FileLog.Warn("control", Status);
            return false;
        }

        Result<FanRuntime> created = FanRuntime.Start(target, Config.Control, FileLogAdapter.Instance);
        if (!created.IsOk)
        {
            Status = created.Error!.Message;
            // 失败原因必须落盘（P-16）：否则界面只显示 Stopped，排查只能靠猜。
            FileLog.Warn("control", "引擎启动失败：" + created.Error);
            return false;
        }

        _runtime = created.Value;
        ActiveProfile = profile.Id;
        Status = $"运行中：{profile.Name}";
        PersistActive(profile.Id);
        FileLog.Info(
            "control",
            profile.Kind == ProfileKinds.Fixed
                ? $"启动固定转速方案 {profile.Id}（{profile.FixedRpm} RPM）"
                : $"启动曲线方案 {profile.Id}（{profile.Curve.Count} 点）");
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

    /// <summary>写一次并启动 PL 漂移看门狗；需要 PawnIO + 管理员权限。</summary>
    public Result<Unit> EnablePowerLimitLock(PowerLimit limit)
    {
        DisablePowerLimitLock();

        Result<MsrPowerLimit> created = MsrPowerLimit.Create();
        if (!created.IsOk)
        {
            _powerLimitMessage = "PL 不可用：" + created.Error;
            FileLog.Warn("pl", _powerLimitMessage);
            return Result<Unit>.Fail(created.Error!);
        }

        PowerLimitWatchdog watchdog = new(created.Value, new SystemClock(), FileLogAdapter.Instance);
        Result<Unit> started = watchdog.Start(limit);
        if (!started.IsOk)
        {
            watchdog.Dispose();
            created.Value.Dispose();
            _powerLimitMessage = "PL 锁定失败：" + started.Error;
            FileLog.Warn("pl", _powerLimitMessage);
            return started;
        }

        _powerLimit = created.Value;
        _watchdog = watchdog;
        _powerLimitMessage = null;
        FileLog.Info(
            "pl",
            $"PL 锁定已启用：PL1 {limit.Pl1Watts:0.#} W / PL2 {limit.Pl2Watts:0.#} W / {limit.DurationSeconds} s");
        return Result<Unit>.Ok(Unit.Value);
    }

    public void DisablePowerLimitLock()
    {
        _watchdog?.Dispose();
        _watchdog = null;
        _powerLimit?.Dispose();
        _powerLimit = null;
        _powerLimitMessage = null;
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

    public void Dispose()
    {
        StopEngine();
        DisablePowerLimitLock();
    }
}
