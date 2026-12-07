namespace FanControl.Abstractions;

/// <summary>摄氏温度。</summary>
public readonly record struct Temperature(double Celsius);

/// <summary>一次风扇状态采样。</summary>
public readonly record struct FanState(int Fan0Rpm, int Fan1Rpm, byte Mode);

public interface ITemperatureSource
{
    string Name { get; }

    Result<Temperature> Read();
}

public interface IFanController
{
    Result<Unit> Initialize();

    Result<FanState> Read();

    Result<Unit> SetTargetRpm(int fan, int rpm);

    Result<Unit> RestoreAuto();
}

public enum EngineState
{
    Stopped = 0,
    Monitoring = 1,
    Degraded = 2,
    SafeMode = 3,
}

/// <summary>引擎每秒发布的不可变快照。UI/VM 只读它，不直接接触硬件。</summary>
public sealed record SystemSnapshot(
    DateTimeOffset Timestamp,
    double? CpuCelsius,
    int? Fan0Rpm,
    int? Fan1Rpm,
    byte? EcMode,
    EngineState State,
    string? Message,
    int? TargetFan0Rpm = null,
    int? TargetFan1Rpm = null)
{
    public bool IsHealthy => State == EngineState.Monitoring;
}

public interface IControlEngine : IDisposable
{
    SystemSnapshot Snapshot { get; }

    event Action<SystemSnapshot>? SnapshotUpdated;

    Result<Unit> Start();

    void Stop();
}

public enum LogLevel
{
    Debug = 0,
    Info = 1,
    Warn = 2,
    Error = 3,
    Fatal = 4,
}

public interface ILog
{
    void Write(LogLevel level, string category, string message);
}

/// <summary>默认空日志，便于测试与未配置日志时使用。</summary>
public sealed class NullLog : ILog
{
    public static readonly NullLog Instance = new();

    public void Write(LogLevel level, string category, string message)
    {
    }
}
