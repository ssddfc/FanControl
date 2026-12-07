namespace FanControl.Abstractions;

/// <summary>闭环控制参数；默认值来自实机标定。</summary>
public sealed record ControlTuning(
    int MinRpm = 1000,
    int MaxFan0Rpm = 7163,
    int MaxFan1Rpm = 6933,
    int DeadbandRpm = 150,
    double TemperatureAlpha = 0.2);
