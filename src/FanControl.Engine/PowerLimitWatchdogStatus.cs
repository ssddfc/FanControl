using FanControl.Abstractions;

namespace FanControl.Engine;

/// <summary>看门狗一次检查后的状态快照（UI 只读）。</summary>
public sealed record PowerLimitWatchdogStatus(
    bool Enabled,
    DateTimeOffset? CheckedAt,
    double? Pl1Watts,
    double? Pl2Watts,
    double? DurationSeconds,
    int DriftCount,
    int RewriteCount,
    string? Message);
