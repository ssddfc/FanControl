using FanControl.Abstractions;

namespace FanControl.Engine;

/// <summary>
/// 只读监控引擎：每秒采样温度与风扇状态，发布不可变快照。
/// 控制循环在自己的线程里跑，UI 关闭也不受影响；测试直接调 <see cref="Tick"/>，不需要线程。
/// </summary>
public sealed class ControlEngine : IControlEngine
{
    private const int DegradeAfter = 3;
    private const int SafeModeAfter = 10;

    private readonly ITemperatureSource _temperature;
    private readonly IFanController _fans;
    private readonly IClock _clock;
    private readonly ILog _log;
    private readonly TimeSpan _interval;
    private readonly CancellationTokenSource _cts = new();

    private Thread? _thread;
    private int _temperatureFailures;
    private int _fanFailures;
    private double? _lastCelsius;
    private SystemSnapshot _snapshot;
    private EngineState _lastLoggedState = EngineState.Stopped;
    private bool _disposed;

    public ControlEngine(
        ITemperatureSource temperature,
        IFanController fans,
        IClock clock,
        ILog? log = null,
        TimeSpan? interval = null)
    {
        _temperature = temperature;
        _fans = fans;
        _clock = clock;
        _log = log ?? NullLog.Instance;
        _interval = interval ?? TimeSpan.FromSeconds(1);
        _snapshot = new SystemSnapshot(clock.Now, null, null, null, null, EngineState.Stopped, null);
    }

    public SystemSnapshot Snapshot => Volatile.Read(ref _snapshot);

    public event Action<SystemSnapshot>? SnapshotUpdated;

    public Result<Unit> Start()
    {
        Result<Unit> initialized = _fans.Initialize();
        if (!initialized.IsOk)
        {
            Publish(new SystemSnapshot(
                _clock.Now, _lastCelsius, null, null, null, EngineState.SafeMode, initialized.Error!.ToString()));
            return Result<Unit>.Fail(initialized.Error!);
        }

        _thread = new Thread(Loop)
        {
            IsBackground = true,
            Name = "FanControl.Engine",
        };
        _thread.Start();
        return Result<Unit>.Ok(Unit.Value);
    }

    public void Stop()
    {
        _cts.Cancel();
        _thread?.Join(TimeSpan.FromSeconds(2));
        _thread = null;
        Publish(new SystemSnapshot(
            _clock.Now, _lastCelsius, null, null, null, EngineState.Stopped, null));
    }

    /// <summary>采样一次并发布快照。测试直接调用；正常运行时由监控线程每秒调用。</summary>
    public SystemSnapshot Tick()
    {
        DateTimeOffset now = _clock.Now;
        Result<Temperature> temperature = _temperature.Read();
        Result<FanState> fans = _fans.Read();

        if (temperature.IsOk)
        {
            _temperatureFailures = 0;
            _lastCelsius = temperature.Value.Celsius;
        }
        else
        {
            _temperatureFailures++;
        }

        if (fans.IsOk)
        {
            _fanFailures = 0;
        }
        else
        {
            _fanFailures++;
        }

        int failures = Math.Max(_temperatureFailures, _fanFailures);
        EngineState state = EngineState.Monitoring;
        string? message = null;

        if (failures >= SafeModeAfter)
        {
            state = EngineState.SafeMode;
            message = $"连续失败 {failures} 次，进入安全模式";
        }
        else if (failures >= DegradeAfter)
        {
            state = EngineState.Degraded;
            message = $"连续失败 {failures} 次，已降级";
        }
        else if (!temperature.IsOk)
        {
            message = temperature.Error!.ToString();
        }
        else if (!fans.IsOk)
        {
            message = fans.Error!.ToString();
        }

        SystemSnapshot snapshot = new(
            now,
            temperature.IsOk ? temperature.Value.Celsius : _lastCelsius,
            fans.IsOk ? fans.Value.Fan0Rpm : null,
            fans.IsOk ? fans.Value.Fan1Rpm : null,
            fans.IsOk ? fans.Value.Mode : null,
            state,
            message);

        Publish(snapshot);
        return snapshot;
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        Stop();
        _cts.Dispose();
    }

    private void Loop()
    {
        while (!_cts.IsCancellationRequested)
        {
            try
            {
                Tick();
            }
            catch (Exception ex)
            {
                _log.Write(LogLevel.Fatal, "engine", "监控循环未预期异常：" + ex);
            }

            _cts.Token.WaitHandle.WaitOne(_interval);
        }
    }

    private void Publish(SystemSnapshot snapshot)
    {
        Volatile.Write(ref _snapshot, snapshot);
        SnapshotUpdated?.Invoke(snapshot);

        if (snapshot.State != _lastLoggedState)
        {
            _lastLoggedState = snapshot.State;
            _log.Write(LogLevel.Info, "engine", $"{snapshot.State} {snapshot.Message}");
        }
    }
}
