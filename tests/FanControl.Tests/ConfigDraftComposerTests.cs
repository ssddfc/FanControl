using FanControl.Abstractions;

namespace FanControl.Tests;

public static class ConfigDraftComposerTests
{
    private static readonly List<FanCurvePointConfig> NewCurve = new()
    {
        new(40, 1200),
        new(60, 2600),
        new(80, 5200),
        new(100, 7163),
    };

    [Test]
    public static void Compose_CurveProfile_UpdatesCurveAndPowerLimit()
    {
        AppConfig config = AppConfig.CreateDefault();

        Result<AppConfig> result = ConfigDraftComposer.Compose(
            config, "balanced", NewCurve, null, 28, 40, 8, locked: true);

        Check.True(result.IsOk, result.Error?.ToString() ?? "曲线方案应合成成功");
        AppConfig updated = result.Value;
        Check.Equal("balanced", updated.ActiveProfile, "应用后 ActiveProfile");
        Check.Equal(4, updated.Profiles.First(p => p.Id == "balanced").Curve.Count, "曲线点已替换");
        Check.Close(28, updated.PowerLimit.Pl1Watts, 0.001, "PL1");
        Check.Close(40, updated.PowerLimit.Pl2Watts, 0.001, "PL2");
        Check.True(updated.PowerLimit.Locked, "锁定状态");
    }

    [Test]
    public static void Compose_FixedProfile_UpdatesRpm()
    {
        AppConfig config = AppConfig.CreateDefault();
        config = ProfileEditor.Add(config, "固定", ProfileKinds.Fixed, 2500, out string id).Value;

        Result<AppConfig> result = ConfigDraftComposer.Compose(
            config, id, null, 3200, 30, 38, 8, locked: false);

        Check.True(result.IsOk, result.Error?.ToString() ?? "固定方案应合成成功");
        Check.Equal(3200, result.Value.Profiles.First(p => p.Id == id).FixedRpm ?? -1, "固定转速已更新");
        Check.True(result.Value.PowerLimit.Locked == false, "未锁定");
    }

    [Test]
    public static void Compose_InvalidCurve_IsRejected()
    {
        AppConfig config = AppConfig.CreateDefault();

        Result<AppConfig> result = ConfigDraftComposer.Compose(
            config, "balanced", new List<FanCurvePointConfig> { new(50, 2000) }, null, 30, 38, 8, false);

        Check.True(!result.IsOk, "单点曲线应被拒绝");
        Check.Equal(ErrorCodes.Fc1001, result.Error!.Code, "错误码");
    }

    [Test]
    public static void Compose_InvalidPowerLimit_IsRejected()
    {
        AppConfig config = AppConfig.CreateDefault();

        Result<AppConfig> result = ConfigDraftComposer.Compose(
            config, "balanced", NewCurve, null, 35, 30, 8, false);

        Check.True(!result.IsOk, "PL2 < PL1 应被拒绝");
        Check.Equal(ErrorCodes.Fc3002, result.Error!.Code, "错误码");
    }

    [Test]
    public static void Compose_UnknownProfile_IsRejected()
    {
        AppConfig config = AppConfig.CreateDefault();

        Result<AppConfig> result = ConfigDraftComposer.Compose(
            config, "missing", NewCurve, null, 30, 38, 8, false);

        Check.True(!result.IsOk, "不存在的方案应被拒绝");
        Check.Equal(ErrorCodes.Fc1005, result.Error!.Code, "错误码");
    }

    [Test]
    public static void Compose_DoesNotMutateInput()
    {
        AppConfig config = AppConfig.CreateDefault();

        _ = ConfigDraftComposer.Compose(config, "balanced", NewCurve, null, 28, 40, 8, true);

        Check.Equal(5, config.Profiles.First(p => p.Id == "balanced").Curve.Count, "原配置曲线不应被改动");
        Check.True(!config.PowerLimit.Locked, "原配置 PL 不应被改动");
    }
}
