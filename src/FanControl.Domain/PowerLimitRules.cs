namespace FanControl.Domain;

/// <summary>
/// PL 设定的安全规则（来自旧项目实测与 docs/SAFETY.md）：
/// PL1 2–38 W、PL2 5–50 W、PL2 ≥ PL1、时间窗 1–16 s；
/// PL2 &gt;45 W 时时间窗 ≤8 s；PL1 &gt;35 W 且 PL2 &gt;45 W 不允许。
/// </summary>
public static class PowerLimitRules
{
    public const double MinPl1 = 2;
    public const double MaxPl1 = 38;
    public const double MinPl2 = 5;
    public const double MaxPl2 = 50;
    public const int MinSeconds = 1;
    public const int MaxSeconds = 16;

    private static readonly int[] EncodableSeconds = { 1, 2, 4, 8, 16 };

    /// <summary>硬件只能编码 1/2/4/8/16 s；UI 与 CLI 在写入前必须检查。</summary>
    public static bool IsEncodableSeconds(int seconds) => Array.IndexOf(EncodableSeconds, seconds) >= 0;

    public static bool TryValidate(PowerLimit limit, out string? error)
    {
        error = null;

        if (limit.Pl1Watts < MinPl1 || limit.Pl1Watts > MaxPl1)
        {
            error = $"PL1 必须在 {MinPl1}–{MaxPl1} W：{limit.Pl1Watts}";
            return false;
        }

        if (limit.Pl2Watts < MinPl2 || limit.Pl2Watts > MaxPl2)
        {
            error = $"PL2 必须在 {MinPl2}–{MaxPl2} W：{limit.Pl2Watts}";
            return false;
        }

        if (limit.Pl2Watts < limit.Pl1Watts)
        {
            error = $"PL2（{limit.Pl2Watts} W）不能低于 PL1（{limit.Pl1Watts} W）";
            return false;
        }

        if (limit.DurationSeconds < MinSeconds || limit.DurationSeconds > MaxSeconds)
        {
            error = $"时间窗必须在 {MinSeconds}–{MaxSeconds} s：{limit.DurationSeconds}";
            return false;
        }

        if (limit.Pl2Watts > 45 && limit.DurationSeconds > 8)
        {
            error = "PL2 高于 45 W 时时间窗必须 ≤8 s";
            return false;
        }

        if (limit.Pl1Watts > 35 && limit.Pl2Watts > 45)
        {
            error = "PL1 高于 35 W 且 PL2 高于 45 W 的组合不允许";
            return false;
        }

        return true;
    }

    /// <summary>硬件只能精确表示 1/2/4/8/16 s，返回最接近的可编码值（平局取较小）。</summary>
    public static int NearestEncodableSeconds(int seconds)
    {
        int best = EncodableSeconds[0];
        int bestDistance = Math.Abs(seconds - best);

        foreach (int candidate in EncodableSeconds)
        {
            int distance = Math.Abs(seconds - candidate);
            if (distance < bestDistance)
            {
                best = candidate;
                bestDistance = distance;
            }
        }

        return best;
    }
}

/// <summary>MSR 0x610 的 PL1/PL2/时间窗编解码（纯计算，可单测）。</summary>
public static class PowerLimitMsr
{
    public static PowerLimitState Decode(ulong value)
    {
        double pl1 = (value & 0x7FFFUL) / 8.0;
        double pl2 = ((value >> 32) & 0x7FFFUL) / 8.0;
        int exponent = (int)((value >> 49) & 0x1FUL);
        double seconds = Math.Pow(2.0, exponent) / 1024.0;
        return new PowerLimitState(pl1, pl2, seconds);
    }

    /// <summary>在保留其它位（使能位、锁定位等）的前提下写入 PL1/PL2/时间窗。</summary>
    public static ulong Compose(ulong oldValue, PowerLimit limit)
    {
        int exponent = EncodeExponent(limit.DurationSeconds);
        ulong value = oldValue;

        value &= ~0x7FFFUL;
        value |= (ulong)Math.Round(limit.Pl1Watts * 8.0) & 0x7FFFUL;
        value |= 1UL << 15;

        value &= ~(0x7FFFUL << 32);
        value |= ((ulong)Math.Round(limit.Pl2Watts * 8.0) & 0x7FFFUL) << 32;
        value |= 1UL << 47;

        value &= ~(0x1FUL << 49);
        value |= (ulong)(exponent & 0x1F) << 49;
        value |= 1UL << 55;

        return value;
    }

    public static int EncodeExponent(int seconds)
    {
        int nearest = PowerLimitRules.NearestEncodableSeconds(seconds);
        double exponent = Math.Log(nearest * 1024.0, 2.0);
        int rounded = (int)Math.Round(exponent, MidpointRounding.AwayFromZero);
        return Math.Clamp(rounded, 0, 31);
    }
}
