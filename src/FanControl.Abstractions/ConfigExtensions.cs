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

    /// <summary>
    /// 按方案类型产出控制目标：curve → FanCurve，fixed → FixedRpmTarget。
    /// 校验失败时 error 可直接展示给用户。
    /// </summary>
    public static bool TryCreateTarget(
        this FanProfileConfig profile,
        out ITargetRpmSource? target,
        out string? error)
    {
        target = null;
        error = null;

        if (!ProfileKinds.IsKnown(profile.Kind))
        {
            error = $"未知方案类型：{profile.Kind}";
            return false;
        }

        if (profile.Kind == ProfileKinds.Fixed)
        {
            if (profile.FixedRpm is not { } rpm)
            {
                error = "固定转速方案缺少 fixedRpm";
                return false;
            }

            if (!ProfileEditor.TryValidateFixedRpm(rpm, out error))
            {
                return false;
            }

            target = new FixedRpmTarget(rpm);
            return true;
        }

        if (!profile.TryCreateCurve(out FanCurve? curve, out error))
        {
            return false;
        }

        target = curve;
        return true;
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
