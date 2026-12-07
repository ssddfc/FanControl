namespace FanControl.Domain;

/// <summary>PL1/PL2/时间窗（用户设定的目标值）。</summary>
public readonly record struct PowerLimit(double Pl1Watts, double Pl2Watts, int DurationSeconds);

/// <summary>从 MSR 读回的当前值。</summary>
public readonly record struct PowerLimitState(double Pl1Watts, double Pl2Watts, double DurationSeconds);
