using FanControl.Abstractions;
using FanControl.Domain;
using FanControl.Drivers;
using FanControl.Drivers.Config;
using FanControl.Drivers.Ec;
using FanControl.Engine;

namespace FanControl.App;

/// <summary>托盘进程的运行时：加载配置、起停 Engine、切换方案。</summary>
internal sealed class RuntimeController : IDisposable
{
    private readonly SystemClock _clock = new();
    private ControlEngine? _engine;
    private CpuTemperatureSource? _temperature;
    private InpOutClient? _client;

    public RuntimeController(AppConfig config) => Config = config;

    public AppConfig Config { get; }

    public string Status { get; private set; } = "未启动";

    public string? ActiveProfile { get; private set; }

    public SystemSnapshot Snapshot => _engine?.Snapshot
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

        bool ok = FanCurve.TryCreate(
            profile.Curve.Select(p => new FanCurvePoint(p.Celsius, p.Rpm)),
            out FanCurve? curve,
            out string? curveError);

        if (!ok || curve is null)
        {
            Status = $"曲线无效：{curveError}";
            return false;
        }

        Result<CpuTemperatureSource> temperature = CpuTemperatureSource.Create();
        if (!temperature.IsOk)
        {
            Status = temperature.Error!.Message;
            return false;
        }

        Result<InpOutClient> client = InpOutClient.Open();
        if (!client.IsOk)
        {
            temperature.Value.Dispose();
            Status = client.Error!.Message;
            return false;
        }

        ControlTuning tuning = new(
            Config.Control.MinRpm,
            Config.Control.MaxRpmFan0,
            Config.Control.MaxRpmFan1,
            Config.Control.DeadbandRpm);

        EcFanReader fans = new(new InpOutPortIo(client.Value), _clock);
        ControlEngine engine = new(
            temperature.Value,
            fans,
            _clock,
            NullLog.Instance,
            TimeSpan.FromMilliseconds(Config.Control.TickMs),
            curve,
            Config.Control.RampRpmPerSecond,
            tuning);

        Result<Unit> started = engine.Start();
        if (!started.IsOk)
        {
            engine.Dispose();
            client.Value.Dispose();
            temperature.Value.Dispose();
            Status = started.Error!.Message;
            return false;
        }

        _engine = engine;
        _client = client.Value;
        _temperature = temperature.Value;
        ActiveProfile = profile.Id;
        Status = $"运行中：{profile.Name}";
        return true;
    }

    public void RestoreAuto()
    {
        StopEngine();
        Status = "已恢复自动";
    }

    public void StopEngine()
    {
        _engine?.Dispose();
        _engine = null;
        _temperature?.Dispose();
        _temperature = null;
        _client?.Dispose();
        _client = null;
        ActiveProfile = null;
    }

    public void Dispose() => StopEngine();
}
