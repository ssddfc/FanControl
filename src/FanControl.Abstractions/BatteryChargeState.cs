namespace FanControl.Abstractions;

/// <summary>
/// EC 中的电池充电阈值状态（docs/HARDWARE.md §9）。
/// Enabled=false 表示不限制；LowerPercent 是停止充电阈值；UpperPercent 是上阈值。
/// </summary>
public readonly record struct BatteryChargeState(bool Enabled, int LowerPercent, int UpperPercent);
