namespace FanControl.Domain;

/// <summary>
/// CPU 封装温度：TjMax(MSR 0x1A2 bits16–23) − readout(MSR 0x1B1 bits16–22)。
/// 来源：旧版 FanCurve.cs 实测；越界返回 null，由调用方决定如何降级。
/// </summary>
public static class CpuTemperature
{
    public const int MinPlausibleCelsius = -10;
    public const int MaxPlausibleCelsius = 120;
    public const int FallbackTjMax = 100;

    public static double? FromMsr(ulong packetThermStatus, ulong temperatureTarget)
    {
        int readout = (int)((packetThermStatus >> 16) & 0x7F);
        int tjMax = (int)((temperatureTarget >> 16) & 0xFF);
        if (tjMax <= 0 || tjMax > 125)
        {
            tjMax = FallbackTjMax;
        }

        double celsius = tjMax - readout;
        if (celsius < MinPlausibleCelsius || celsius > MaxPlausibleCelsius)
        {
            return null;
        }

        return celsius;
    }
}

/// <summary>
/// EC 转速：本机（BIOS 1.00）实测 EC 直接返回 RPM 数值本身。
/// 证据：D7 目标 4000 RPM → 读回 3930；D6 raw 193 → 读回 6900（声音明显最大）。
/// 旧参考项目的 `2156250 / count` 公式在本机不成立（会让读数反向）。
/// </summary>
public static class EcRpm
{
    public const int MaxPlausibleRpm = 16_000;

    public static int? FromCount(int count)
    {
        if (count < 0 || count > MaxPlausibleRpm)
        {
            return null;
        }

        return count;
    }
}

/// <summary>EC 直接 PWM 的 raw 范围：15 关闭，18 最低连续，193 满速（旧版实测）。</summary>
public static class EcDuty
{
    public const int MinRaw = 15;
    public const int MaxRaw = 193;

    public static int Clamp(int raw) => raw < MinRaw ? MinRaw : raw > MaxRaw ? MaxRaw : raw;
}
