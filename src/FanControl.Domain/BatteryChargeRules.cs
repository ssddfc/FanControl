namespace FanControl.Domain;

/// <summary>
/// 电池充电上限规则：用户可调 80–100%；100% 表示不限制（关闭）。
/// 硬件（P916F-PTL EC PM2 F1/F2/F3，docs/HARDWARE.md §9）接受 0–100 的整数百分比，
/// 但产品上只开放 80–100，避免长时间低电量循环。
/// </summary>
public static class BatteryChargeRules
{
    public const int MinPercent = 80;
    public const int MaxPercent = 100;
    public const int DefaultPercent = 80;

    /// <summary>上限 = 100% 等价于关闭（写入 enabled=0 与 0/0/0 阈值）。</summary>
    public const int OffPercent = 100;

    public static bool TryValidate(int percent, out string? error)
    {
        error = null;
        if (percent < MinPercent || percent > MaxPercent)
        {
            error = $"电池充电上限必须在 {MinPercent}–{MaxPercent}%：{percent}";
            return false;
        }

        return true;
    }

    public static bool IsLimitActive(int percent) => percent < OffPercent;
}
