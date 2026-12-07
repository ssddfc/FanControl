using FanControl.Abstractions;
using FanControl.Domain;

namespace FanControl.Tests;

public static class ProfileEditorTests
{
    [Test]
    public static void ProfileEditor_AddCurve_CreatesCustomId()
    {
        AppConfig config = AppConfig.CreateDefault();

        Result<AppConfig> added = ProfileEditor.Add(config, "夜间", ProfileKinds.Curve, null, out string id);

        Check.True(added.IsOk, added.Error?.ToString() ?? "新建曲线方案应成功");
        Check.Equal("custom-1", id, "第一个自建方案 id");
        Check.Equal(3, added.Value.Profiles.Count, "方案数 +1");
        FanProfileConfig created = added.Value.Profiles[^1];
        Check.Equal(ProfileKinds.Curve, created.Kind, "默认类型为曲线");
        Check.True(created.Curve.Count >= 2, "曲线方案应带默认曲线点");
        Check.Equal("balanced", config.ActiveProfile, "新建不应改变默认方案");
    }

    [Test]
    public static void ProfileEditor_AddFixed_StoresRpm()
    {
        AppConfig config = AppConfig.CreateDefault();

        Result<AppConfig> added = ProfileEditor.Add(config, "游戏", ProfileKinds.Fixed, 3500, out string id);

        Check.True(added.IsOk, added.Error?.ToString() ?? "新建固定方案应成功");
        FanProfileConfig created = added.Value.Profiles[^1];
        Check.Equal(ProfileKinds.Fixed, created.Kind, "类型");
        Check.Equal(3500, created.FixedRpm ?? -1, "固定转速");
        Check.Equal(0, created.Curve.Count, "固定方案不需要曲线点");
        Check.Equal("fixed-1", id, "固定方案 id 前缀");
    }

    [Test]
    public static void ProfileEditor_Add_RejectsDuplicateAndInvalid()
    {
        AppConfig config = AppConfig.CreateDefault();

        Result<AppConfig> duplicate = ProfileEditor.Add(config, "平衡", ProfileKinds.Curve, null, out _);
        Check.True(!duplicate.IsOk, "重名应被拒绝");
        Check.Equal(ErrorCodes.Fc1006, duplicate.Error!.Code, "重名错误码");

        Result<AppConfig> tooFast = ProfileEditor.Add(config, "超速", ProfileKinds.Fixed, 9000, out _);
        Check.True(!tooFast.IsOk, "固定转速超上限应被拒绝");
        Check.Equal(ErrorCodes.Fc1001, tooFast.Error!.Code, "参数错误码");

        Result<AppConfig> tooSlow = ProfileEditor.Add(config, "太慢", ProfileKinds.Fixed, 200, out _);
        Check.True(!tooSlow.IsOk, "固定转速低于控制下限应被拒绝");

        Result<AppConfig> missingRpm = ProfileEditor.Add(config, "缺转速", ProfileKinds.Fixed, null, out _);
        Check.True(!missingRpm.IsOk, "固定方案缺 rpm 应被拒绝");

        Result<AppConfig> badKind = ProfileEditor.Add(config, "未知", "auto", null, out _);
        Check.True(!badKind.IsOk, "未知类型应被拒绝");
    }

    [Test]
    public static void ProfileEditor_Add_UsesNextFreeId()
    {
        AppConfig config = AppConfig.CreateDefault();
        config = ProfileEditor.Add(config, "固定一", ProfileKinds.Fixed, 2500, out _).Value;
        config = ProfileEditor.Add(config, "固定二", ProfileKinds.Fixed, 2600, out string secondId).Value;

        Check.Equal("fixed-2", secondId, "第二个固定方案 id");
    }

    [Test]
    public static void ProfileEditor_Rename_KeepsIdAndRejectsDuplicate()
    {
        AppConfig config = AppConfig.CreateDefault();

        Result<AppConfig> renamed = ProfileEditor.Rename(config, "balanced", "日常");
        Check.True(renamed.IsOk, "重命名应成功");
        Check.Equal("日常", renamed.Value.Profiles[0].Name, "名称已更新");
        Check.Equal("balanced", renamed.Value.Profiles[0].Id, "id 不变");

        Result<AppConfig> duplicate = ProfileEditor.Rename(config, "balanced", "静音");
        Check.True(!duplicate.IsOk, "改成已有的名称应被拒绝");
        Check.Equal(ErrorCodes.Fc1006, duplicate.Error!.Code, "重名错误码");

        Result<AppConfig> missing = ProfileEditor.Rename(config, "nope", "随便");
        Check.True(!missing.IsOk, "不存在的方案应被拒绝");
        Check.Equal(ErrorCodes.Fc1005, missing.Error!.Code, "不存在错误码");
    }

    [Test]
    public static void ProfileEditor_Remove_ReassignsDefault()
    {
        AppConfig config = AppConfig.CreateDefault();
        config = ProfileEditor.Add(config, "夜间", ProfileKinds.Curve, null, out string id).Value;
        config = ProfileEditor.SetDefault(config, id).Value;

        Result<AppConfig> removed = ProfileEditor.Remove(config, id);

        Check.True(removed.IsOk, "删除应成功");
        Check.Equal(2, removed.Value.Profiles.Count, "方案数 -1");
        Check.True(
            removed.Value.Profiles.Any(p => p.Id == removed.Value.ActiveProfile),
            "删掉默认方案后应改选剩余方案");
        Check.True(removed.Value.Profiles.All(p => p.Id != id), "被删方案不再存在");
    }

    [Test]
    public static void ProfileEditor_Remove_RejectsLastProfile()
    {
        AppConfig single = AppConfig.CreateDefault() with
        {
            Profiles = AppConfig.CreateDefault().Profiles.Take(1).ToList(),
        };

        Result<AppConfig> removed = ProfileEditor.Remove(single, "balanced");

        Check.True(!removed.IsOk, "最后一个方案不能删");
        Check.Equal(ErrorCodes.Fc1007, removed.Error!.Code, "错误码");
    }

    [Test]
    public static void ProfileEditor_SetFixedRpm_OnlyForFixedProfiles()
    {
        AppConfig config = AppConfig.CreateDefault();
        config = ProfileEditor.Add(config, "固定", ProfileKinds.Fixed, 2500, out string fixedId).Value;

        Result<AppConfig> updated = ProfileEditor.SetFixedRpm(config, fixedId, 2800);
        Check.True(updated.IsOk, "改固定转速应成功");
        Check.Equal(2800, updated.Value.Profiles.First(p => p.Id == fixedId).FixedRpm ?? -1, "新转速");

        Result<AppConfig> curveProfile = ProfileEditor.SetFixedRpm(config, "balanced", 3000);
        Check.True(!curveProfile.IsOk, "曲线方案不能设固定转速");

        Result<AppConfig> curveOnFixed = ProfileEditor.SetCurve(config, fixedId, AppConfig.CreateDefaultCurve());
        Check.True(!curveOnFixed.IsOk, "固定方案不能设曲线");
    }

    [Test]
    public static void ConfigExtensions_FixedProfile_CreatesFixedTarget()
    {
        FanProfileConfig profile = new("fixed", "固定", new())
        {
            Kind = ProfileKinds.Fixed,
            FixedRpm = 3200,
        };

        bool ok = profile.TryCreateTarget(out ITargetRpmSource? target, out string? error);

        Check.True(ok, error ?? "固定目标应创建成功");
        Check.True(target is FixedRpmTarget, "应为 FixedRpmTarget");
        Check.Equal(3200, target!.Evaluate(95), "固定目标忽略温度");
    }

    [Test]
    public static void ConfigExtensions_CurveProfile_CreatesCurve()
    {
        FanProfileConfig profile = AppConfig.CreateDefault().Profiles[0];

        bool ok = profile.TryCreateTarget(out ITargetRpmSource? target, out string? error);

        Check.True(ok, error ?? "曲线目标应创建成功");
        Check.True(target is FanCurve, "应为 FanCurve");
    }

    [Test]
    public static void ConfigExtensions_UnknownKind_Fails()
    {
        FanProfileConfig profile = new("x", "X", new()) { Kind = "auto" };

        Check.True(
            !profile.TryCreateTarget(out ITargetRpmSource? target, out string? error) && target is null && error is not null,
            "未知类型应失败");
    }
}
