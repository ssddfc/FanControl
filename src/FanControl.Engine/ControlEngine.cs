using FanControl.Abstractions;
using FanControl.Domain;

namespace FanControl.Engine;

/// <summary>
/// 监控 + 可选闭环控制引擎。
/// 只读模式（target = null）：每秒采样并发布快照。
/// 控制模式（传入目标来源，曲线或固定转速）：温度 → 目标 → 限幅（峰值上限）→ 限速 → D7/D8 → 读回；
/// 写入失败或连续读失败时立即恢复自动并进入 SafeMode。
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
    private readonly ITargetRpmSource? _target;
    private readonly ControlTuning _tuning;
    private readonly FanRampLimiter _ramp0;
    private readonly FanRampLimiter _ramp1;
    private readonly CancellationTokenSource _cts = new();

    private Thread? _thread;
    private int _temperatureFailures;
    private int _fanFailures;
    private double? _lastCelsius;
    private double? _smoothedCelsius;
    private int _lastAppliedFan0 = -1;
    private int _lastAppliedFan1 = -1;
    private bool _firstTargetLogged;
    private bool _controlEngaged;
    private DateTimeOffset _lastTick = DateTimeOffset.MinValue;
    private SystemSnapshot _snapshot;
    private EngineState _lastLoggedState = EngineState.Stopped;
    private bool _disposed;

    public ControlEngine(
        ITemperatureSource temperature,
        IFanController fans,
        IClock clock,
        ILog? log = null,
        TimeSpan? interval = null,
        ITargetRpmSource? target = null,
        int maxRampRpmPerSecond = 800,
        ControlTuning? tuning = null)
    {
        _temperature = temperature;
        _fans = fans;
        _clock = clock;
        _log = log ?? NullLog.Instance;
        _interval = interval ?? TimeSpan.FromSeconds(1);
        _target = target;
        _tuning = tuning ?? new ControlTuning();
        _ramp0 = new FanRampLimiter(maxRampRpmPerSecond);
        _ramp1 = new FanRampLimiter(maxRampRpmPerSecond);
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

        if (_controlEngaged)
        {
            _controlEngaged = false;
            _fans.RestoreAuto();
        }

        Publish(new SystemSnapshot(
            _clock.Now, _lastCelsius, null, null, null, EngineState.Stopped, null));
    }

    /// <summary>采样一次并发布快照。测试直接调用；正常运行时由监控线程每秒调用。</summary>
    public SystemSnapshot Tick()
    {
        DateTimeOffset now = _clock.Now;
        double elapsedSeconds = _lastTick == DateTimeOffset.MinValue
            ? _interval.TotalSeconds
            : Math.Max(0.05, (now - _lastTick).TotalSeconds);
        _lastTick = now;

        Result<Temperature> temperature = _temperature.Read();
        Result<FanState> fans = _fans.Read();

        if (temperature.IsOk)
        {
            _temperatureFailures = 0;
            _lastCelsius = temperature.Value.Celsius;
            _smoothedCelsius = _smoothedCelsius is null
                ? temperature.Value.Celsius
                : _smoothedCelsius.Value + (_tuning.TemperatureAlpha * (temperature.Value.Celsius - _smoothedCelsius.Value));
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

        int? target0 = null;
        int? target1 = null;

        if (_target is not null && temperature.IsOk && state != EngineState.SafeMode)
        {
            double controlCelsius = _smoothedCelsius ?? temperature.Value.Celsius;
            double desired = _target.Evaluate(controlCelsius);
            int want0 = ClampTarget(0, (int)Math.Round(desired, MidpointRounding.AwayFromZero));
            int want1 = ClampTarget(1, (int)Math.Round(desired, MidpointRounding.AwayFromZero));
            int next0 = _ramp0.Next(want0, elapsedSeconds);
            int next1 = _ramp1.Next(want1, elapsedSeconds);
            target0 = next0;
            target1 = next1;

            bool changed = Math.Abs(next0 - _lastAppliedFan0) >= _tuning.DeadbandRpm
                || Math.Abs(next1 - _lastAppliedFan1) >= _tuning.DeadbandRpm;
            if (changed)
            {
                Result<Unit> write0 = _fans.SetTargetRpm(0, next0);
                Result<Unit> write1 = write0.IsOk
                    ? _fans.SetTargetRpm(1, next1)
                    : Result<Unit>.Fail(write0.Error!);

                if (write0.IsOk && write1.IsOk)
                {
                    _lastAppliedFan0 = next0;
                    _lastAppliedFan1 = next1;
                    _controlEngaged = true;

                    if (!_firstTargetLogged)
                    {
                        _firstTargetLogged = true;
                        _log.Write(
                            LogLevel.Info,
                            "control",
                            $"首次下发目标 风扇0={next0} 风扇1={next1} RPM " +
                            $"bootMs={Environment.TickCount64}");
                    }
                }
                else
                {
                    Result<Unit> restore = _fans.RestoreAuto();
                    _controlEngaged = false;
                    _lastAppliedFan0 = -1;
                    _lastAppliedFan1 = -1;
                    target0 = null;
                    target1 = null;
                    state = EngineState.SafeMode;
                    message = "写入目标转速失败，已交还固件自动"
                        + (restore.IsOk ? string.Empty : $"（恢复失败：{restore.Error}）");
                    _log.Write(LogLevel.Error, "engine", message);
                }
            }
        }

        if (state == EngineState.SafeMode && _controlEngaged)
        {
            _fans.RestoreAuto();
            _controlEngaged = false;
            _lastAppliedFan0 = -1;
            _lastAppliedFan1 = -1;
            target0 = null;
            target1 = null;
        }

        SystemSnapshot snapshot = new(
            now,
            temperature.IsOk ? temperature.Value.Celsius : _lastCelsius,
            fans.IsOk ? fans.Value.Fan0Rpm : null,
            fans.IsOk ? fans.Value.Fan1Rpm : null,
            fans.IsOk ? fans.Value.Mode : null,
            state,
            message,
            target0,
            target1);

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

    private int ClampTarget(int fan, int rpm)
    {
        int max = Math.Min(fan == 0 ? _tuning.MaxFan0Rpm : _tuning.MaxFan1Rpm, FanLimits.MaxRpm(fan));
        int min = Math.Max(0, _tuning.MinRpm);
        return rpm < min ? min : rpm > max ? max : rpm;
    }

    private void Loop()    {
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
