using FanControl.Domain;

namespace FanControl.Tests;

public static class FanPolicyTests
{
    [Test]
    public static void FanLimits_ClampToMeasuredPeak()
    {
        Check.Equal(7163, FanLimits.Clamp(0, 8000), "风扇 0 上限 7163");
        Check.Equal(6933, FanLimits.Clamp(1, 8000), "风扇 1 上限 6933");
        Check.Equal(0, FanLimits.Clamp(0, -5), "下限 0");
        Check.Equal(3000, FanLimits.Clamp(0, 3000), "范围内不变");
    }

    [Test]
    public static void FanLimits_ClampControl_HasMinimum()
    {
        Check.Equal(1000, FanLimits.ClampControl(0, 200), "控制下限 1000");
        Check.Equal(7163, FanLimits.ClampControl(0, 9000), "控制上限 7163");
        Check.Equal(3000, FanLimits.ClampControl(0, 3000), "范围内不变");
    }

    [Test]
    public static void FanCurve_InterpolatesLinearly()
    {
        bool ok = FanCurve.TryCreate(
            new[]
            {
                new FanCurvePoint(40, 1000),
                new FanCurvePoint(60, 3000),
            },
            out FanCurve? curve,
            out string? error);

        Check.True(ok, $"构造失败：{error}");
        Check.Equal(2000, curve!.Evaluate(50), "中点插值");
        Check.Equal(1000, curve.Evaluate(30), "低于端点取左值");
        Check.Equal(3000, curve.Evaluate(80), "高于端点取右值");
    }

    [Test]
    public static void FanCurve_RejectsTooFewPoints()
    {
        bool ok = FanCurve.TryCreate(new[] { new FanCurvePoint(50, 2000) }, out _, out string? error);
        Check.True(!ok && error is not null, "单点曲线应被拒绝");
    }

    [Test]
    public static void FanCurve_RejectsDuplicateTemperature()
    {
        bool ok = FanCurve.TryCreate(
            new[] { new FanCurvePoint(50, 2000), new FanCurvePoint(50, 3000) },
            out _,
            out string? error);
        Check.True(!ok && error is not null, "重复温度点应被拒绝");
    }

    [Test]
    public static void FanRamp_LimitsUpwardStep()
    {
        FanRampLimiter ramp = new(800);
        Check.Equal(1000, ramp.Next(1000, 1.0), "首帧直接到位");
        Check.Equal(1800, ramp.Next(5000, 1.0), "每秒最多 +800");
        Check.Equal(2600, ramp.Next(5000, 1.0), "继续 +800");
    }

    [Test]
    public static void FanRamp_LimitsDownwardStep()
    {
        FanRampLimiter ramp = new(800);
        ramp.Reset(5000);
        Check.Equal(4200, ramp.Next(1000, 1.0), "每秒最多 -800");
    }
}
