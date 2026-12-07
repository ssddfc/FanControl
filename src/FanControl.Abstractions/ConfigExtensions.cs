using FanControl.Domain;

namespace FanControl.Abstractions;

/// <summary>配置 → 领域对象的单一转换入口，避免各处重复拼装。</summary>
public static class ConfigExtensions
{
    public static bool TryCreateCurve(this FanProfileConfig profile, out FanCurve? curve, out string? error)
    {
        return FanCurve.TryCreate(
            profile.Curve.Select(p => new FanCurvePoint(p.Celsius, p.Rpm)),
            out curve,
            out error);
    }

    public static ControlTuning ToTuning(this ControlSettingsConfig settings)
    {
        return new ControlTuning(
            settings.MinRpm,
            settings.MaxRpmFan0,
            settings.MaxRpmFan1,
            settings.DeadbandRpm);
    }
}
