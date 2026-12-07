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
/// EC 转速：RPM = 2156250 / count（16 位计数），0 表示风扇停转。
/// 来源：FanControl.MechrevoPtl 的 ec-firmware.md §测速；超过 16000 RPM 视为通信异常。
/// </summary>
public static class EcRpm
{
    public const int MaxPlausibleRpm = 16_000;

    public static int? FromCount(int count)
    {
        if (count <= 0)
        {
            return 0;
        }

        int rpm = (int)Math.Round(2_156_250.0 / count, MidpointRounding.AwayFromZero);
        return rpm > MaxPlausibleRpm ? null : rpm;
    }
}

/// <summary>EC 直接 PWM 的 raw 范围：15 关闭，18 最低连续，193 满速（旧版实测）。</summary>
public static class EcDuty
{
    public const int MinRaw = 15;
    public const int MaxRaw = 193;

    public static int Clamp(int raw) => raw < MinRaw ? MinRaw : raw > MaxRaw ? MaxRaw : raw;
}
