namespace FanControl.Domain;

/// <summary>
/// 风扇转速硬上限，来自 2026-12-08 自动模式满载实测峰值：
/// 风扇 0 = 7163 RPM，风扇 1 = 6933 RPM。任何控制输出都不得超过这里。
/// 见 docs/HARDWARE.md §6。
/// </summary>
public static class FanLimits
{
    public const int MinRpm = 0;
    public const int MaxFan0Rpm = 7163;
    public const int MaxFan1Rpm = 6933;

    public static int MaxRpm(int fan) => fan == 0 ? MaxFan0Rpm : MaxFan1Rpm;

    public static int Clamp(int fan, int rpm)
    {
        int max = MaxRpm(fan);
        return rpm < MinRpm ? MinRpm : rpm > max ? max : rpm;
    }
}

/// <summary>曲线上的一个点：温度（°C）与目标转速（RPM）。</summary>
public readonly record struct FanCurvePoint(double Celsius, int Rpm);
