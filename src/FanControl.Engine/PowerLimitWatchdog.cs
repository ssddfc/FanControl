using FanControl.Abstractions;
using FanControl.Domain;

namespace FanControl.Engine;

/// <summary>
/// PL 漂移看门狗：锁定后每 10 s 读 MSR 0x610，目标值与实测相差超过 0.5 W 就重写。
/// 安全约束（docs/SAFETY.md §5）：
/// 1. 只写通过 PowerLimitRules 校验的目标值；
/// 2. 连续 3 次读/写失败立即停止并记 S1，不无限重试；
/// 3. 连续 5 次“写完又被改回”立即停止并记 S1，避免与固件无限对写；
/// 4. 停止或退出时保留当前 PL，不做回滚写入。
/// 生命周期与线程部分的实现见 PowerLimitWatchdog.Control.cs。
/// </summary>
public sealed partial class PowerLimitWatchdog : IDisposable
{
    /// <summary>检查周期：10 s 足以覆盖固件改写节奏，又不会给 EC/MSR 增加明显负载。</summary>
    public static readonly TimeSpan DefaultInterval = TimeSpan.FromSeconds(10);

    /// <summary>漂移容差：硬件量化 1/8 W，0.5 W 可忽略量化误差与读数抖动。</summary>
    public const double DefaultToleranceWatts = 0.5;

    private const int MaxConsecutiveFailures = 3;
    private const int MaxConsecutiveRewrites = 5;
    private const double ReadBackToleranceWatts = 1.5;

    private readonly IPowerLimitController _power;
    private readonly IClock _clock;
    private readonly ILog _log;
    private readonly TimeSpan _interval;
    private readonly double _tolerance;
    private readonly object _gate = new();

    private CancellationTokenSource? _cts;
    private Thread? _thread;
    private PowerLimit? _desired;
    private int _consecutiveFailures;
    private int _consecutiveRewrites;
    private int _driftCount;
    private int _rewriteCount;
    private PowerLimitWatchdogStatus _status = new(false, null, null, null, null, 0, 0, null);
    private bool _disposed;

    public PowerLimitWatchdog(
        IPowerLimitController power,
        IClock clock,
        ILog? log = null,
        TimeSpan? interval = null,
        double toleranceWatts = DefaultToleranceWatts)
    {
        _power = power;
        _clock = clock;
        _log = log ?? NullLog.Instance;
        _interval = interval ?? DefaultInterval;
        _tolerance = Math.Max(0, toleranceWatts);
    }

    public PowerLimitWatchdogStatus Status => Volatile.Read(ref _status);

    public PowerLimit? Desired
    {
        get
        {
            lock (_gate)
            {
                return _desired;
            }
        }
    }

    /// <summary>校验并记住目标值，不启动线程；测试与 Start 共用。</summary>
    public Result<Unit> Configure(PowerLimit limit)
    {
        if (_disposed)
        {
            return Result<Unit>.Fail(new AppError(
                ErrorCodes.Fc3002,
                ErrorSeverity.Rejected,
                "PL 看门狗已释放"));
        }

        if (!PowerLimitRules.TryValidate(limit, out string? error))
        {
            return Result<Unit>.Fail(new AppError(
                ErrorCodes.Fc3002,
                ErrorSeverity.Rejected,
                "PL 参数非法",
                error));
        }

        lock (_gate)
        {
            _desired = limit;
            _consecutiveFailures = 0;
            _consecutiveRewrites = 0;
            _driftCount = 0;
            _rewriteCount = 0;
        }

        Publish(
            true,
            null,
            null,
            $"已锁定 PL1 {limit.Pl1Watts:0.#} W / PL2 {limit.Pl2Watts:0.#} W / {limit.DurationSeconds} s");
        return Result<Unit>.Ok(Unit.Value);
    }

    /// <summary>校验、立即检查一次，然后后台每 10 s 检查。</summary>
    public Result<Unit> Start(PowerLimit limit)
    {
        Result<Unit> configured = Configure(limit);
        if (!configured.IsOk)
        {
            return configured;
        }

        Tick();

        CancellationTokenSource cts = new();
        Thread thread = new(() => Loop(cts.Token))
        {
            IsBackground = true,
            Name = "FanControl.PowerLimitWatchdog",
        };

        lock (_gate)
        {
            _cts = cts;
            _thread = thread;
        }

        thread.Start();
        return Result<Unit>.Ok(Unit.Value);
    }

    /// <summary>一次检查。测试直接调用；Start 也会先同步跑一次。</summary>
    public void Tick()
    {
        PowerLimit? desired;
        lock (_gate)
        {
            desired = _desired;
        }

        if (desired is not { } limit)
        {
            return;
        }

        Result<PowerLimitState> read = _power.Read();
        if (!read.IsOk)
        {
            RegisterFailure("读取 PL 失败：" + read.Error);
            return;
        }

        PowerLimitState state = read.Value;
        double drift = Math.Max(
            Math.Abs(state.Pl1Watts - limit.Pl1Watts),
            Math.Abs(state.Pl2Watts - limit.Pl2Watts));

        if (drift <= _tolerance)
        {
            lock (_gate)
            {
                _consecutiveFailures = 0;
                _consecutiveRewrites = 0;
            }

            Publish(
                true,
                _clock.Now,
                state,
                $"PL 正常（PL1 {state.Pl1Watts:0.#} W / PL2 {state.Pl2Watts:0.#} W）");
            return;
        }

        lock (_gate)
        {
            _driftCount++;
        }

        Result<Unit> apply = _power.Apply(limit);
        if (!apply.IsOk)
        {
            RegisterFailure("重写 PL 失败：" + apply.Error);
            return;
        }

        Result<PowerLimitState> after = _power.Read();
        double afterDrift = after.IsOk
            ? Math.Max(
                Math.Abs(after.Value.Pl1Watts - limit.Pl1Watts),
                Math.Abs(after.Value.Pl2Watts - limit.Pl2Watts))
            : double.PositiveInfinity;

        int rewrites;
        int consecutive;
        lock (_gate)
        {
            _consecutiveFailures = 0;
            _rewriteCount++;
            rewrites = _rewriteCount;
            _consecutiveRewrites = afterDrift > ReadBackToleranceWatts ? _consecutiveRewrites + 1 : 0;
            consecutive = _consecutiveRewrites;
        }

        string message = after.IsOk
            ? $"检测到漂移 {drift:0.##} W，已重写 PL（累计 {rewrites} 次）"
            : "已重写 PL，但回读失败";
        _log.Write(LogLevel.Warn, "pl", message);
        Publish(true, _clock.Now, after.IsOk ? after.Value : state, message);

        if (consecutive >= MaxConsecutiveRewrites)
        {
            StopCore(
                $"PL 连续 {consecutive} 次被改回，看门狗停止（避免与固件反复对写）",
                LogLevel.Error);
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        Stop();
    }
}
