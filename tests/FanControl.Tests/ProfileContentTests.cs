using FanControl.Abstractions;
using FanControl.Drivers.Config;

namespace FanControl.Tests;

/// <summary>方案内容 = 风扇 + 功耗墙 + 电池：校验、迁移与合成。</summary>
public static class ProfileContentTests
{
    private static readonly List<FanCurvePointConfig> NewCurve = new()
    {
        new(40, 1200),
        new(60, 2600),
        new(80, 5200),
        new(100, 7163),
    };

    [Test]
    public static void ProfileContent_Compose_WritesFanPowerAndBattery()
    {
        AppConfig config = AppConfig.CreateDefault().NormalizeProfiles();

        Result<AppConfig> result = ConfigDraftComposer.Compose(
            config, "balanced", NewCurve, null, 28, 40, 8, locked: true,
            batteryEnabled: true, batteryLimitPercent: 90);

        Check.True(result.IsOk, result.Error?.ToString() ?? "应合成成功");
        AppConfig updated = result.Value;
        FanProfileConfig profile = updated.Profiles.First(p => p.Id == "balanced");
        Check.Close(28, profile.PowerLimit!.Pl1Watts, 0.001, "方案 PL1");
        Check.Close(40, profile.PowerLimit!.Pl2Watts, 0.001, "方案 PL2");
        Check.True(profile.PowerLimit!.Locked, "方案锁定");
        Check.True(profile.BatteryCharge!.Enabled, "方案电池启用");
        Check.Equal(90, profile.BatteryCharge!.LimitPercent, "方案电池上限");
        Check.True(updated.PowerLimit.Locked, "旧版全局镜像已同步");
        Check.Equal(90, updated.BatteryCharge.LimitPercent, "旧版全局电池镜像已同步");
    }

    [Test]
    public static void ProfileContent_ComposeWithoutBattery_KeepsExistingProfileBattery()
    {
        AppConfig config = AppConfig.CreateDefault();
        List<FanProfileConfig> profiles = new(config.Profiles);
        profiles[0] = profiles[0] with
        {
            BatteryCharge = new BatteryChargeSettingsConfig { Enabled = true, LimitPercent = 85 },
        };
        config = (config with { Profiles = profiles }).NormalizeProfiles();

        Result<AppConfig> result = ConfigDraftComposer.Compose(
            config, "balanced", NewCurve, null, 22, 30, 8, locked: false);

        Check.True(result.IsOk, result.Error?.ToString() ?? "应合成成功");
        FanProfileConfig profile = result.Value.Profiles.First(p => p.Id == "balanced");
        Check.Equal(85, profile.BatteryCharge!.LimitPercent, "未传电池参数时应保留方案原电池设置");
        Check.Close(22, profile.PowerLimit!.Pl1Watts, 0.001, "PL1 已更新");
    }

    [Test]
    public static void ProfileContent_Compose_InvalidBattery_IsRejected()
    {
        AppConfig config = AppConfig.CreateDefault().NormalizeProfiles();

        Result<AppConfig> result = ConfigDraftComposer.Compose(
            config, "balanced", NewCurve, null, 28, 40, 8, locked: false,
            batteryEnabled: true, batteryLimitPercent: 70);

        Check.True(!result.IsOk, "电池上限越界应被拒绝");
        Check.Equal(ErrorCodes.Fc6004, result.Error!.Code, "电池参数错误码");
    }

    [Test]
    public static void ProfileEditor_Update_ChangesNameAndAllContent()
    {
        AppConfig config = AppConfig.CreateDefault().NormalizeProfiles();

        Result<AppConfig> updated = ProfileEditor.Update(
            config,
            "balanced",
            "游戏",
            ProfileKinds.Fixed,
            3400,
            new PowerLimitSettingsConfig { Pl1Watts = 32, Pl2Watts = 42, DurationSeconds = 8, Locked = true },
            new BatteryChargeSettingsConfig { Enabled = true, LimitPercent = 88 });

        Check.True(updated.IsOk, updated.Error?.ToString() ?? "应更新成功");
        FanProfileConfig profile = updated.Value.Profiles.First(p => p.Id == "balanced");
        Check.Equal("游戏", profile.Name, "名称");
        Check.Equal(ProfileKinds.Fixed, profile.Kind, "风扇类型");
        Check.Equal(3400, profile.FixedRpm ?? -1, "固定转速");
        Check.Close(32, profile.PowerLimit!.Pl1Watts, 0.001, "PL1");
        Check.True(profile.PowerLimit!.Locked, "锁定");
        Check.True(profile.BatteryCharge!.Enabled, "电池启用");
        Check.Equal(88, profile.BatteryCharge!.LimitPercent, "电池上限");

        // 固定 → 曲线：没有曲线点时补默认曲线。
        Result<AppConfig> back = ProfileEditor.Update(
            updated.Value,
            "balanced",
            "平衡",
            ProfileKinds.Curve,
            null,
            profile.PowerLimit!,
            profile.BatteryCharge!);
        Check.True(back.IsOk, back.Error?.ToString() ?? "应切回曲线");
        Check.True(back.Value.Profiles.First(p => p.Id == "balanced").Curve.Count >= 2, "切回曲线补默认点");
    }

    [Test]
    public static void ProfileEditor_AddWithContent_ValidatesSettings()
    {
        AppConfig config = AppConfig.CreateDefault().NormalizeProfiles();

        Result<AppConfig> badBattery = ProfileEditor.Add(
            config,
            "夜间",
            ProfileKinds.Curve,
            null,
            out _,
            new PowerLimitSettingsConfig(),
            new BatteryChargeSettingsConfig { Enabled = true, LimitPercent = 70 });
        Check.True(!badBattery.IsOk, "电池上限越界应拒绝新建");

        Result<AppConfig> badPower = ProfileEditor.Add(
            config,
            "夜间",
            ProfileKinds.Curve,
            null,
            out _,
            new PowerLimitSettingsConfig { Pl1Watts = 35, Pl2Watts = 30 },
            new BatteryChargeSettingsConfig());
        Check.True(!badPower.IsOk, "PL2 < PL1 应拒绝新建");

        Result<AppConfig> good = ProfileEditor.Add(
            config,
            "夜间",
            ProfileKinds.Curve,
            null,
            out _,
            new PowerLimitSettingsConfig { Pl1Watts = 20, Pl2Watts = 28, DurationSeconds = 8 },
            new BatteryChargeSettingsConfig { Enabled = true, LimitPercent = 85 });
        Check.True(good.IsOk, good.Error?.ToString() ?? "完整内容应可新建");
        FanProfileConfig created = good.Value.Profiles[^1];
        Check.Equal(85, created.BatteryCharge!.LimitPercent, "新方案电池内容");
        Check.Close(20, created.PowerLimit!.Pl1Watts, 0.001, "新方案 PL 内容");
    }

    [Test]
    public static void ProfileContent_NormalizeProfiles_MigratesLegacyGlobals()
    {
        AppConfig legacy = AppConfig.CreateDefault() with
        {
            PowerLimit = new PowerLimitSettingsConfig
            {
                Pl1Watts = 28,
                Pl2Watts = 40,
                DurationSeconds = 8,
                Locked = true,
            },
            BatteryCharge = new BatteryChargeSettingsConfig { Enabled = true, LimitPercent = 85 },
        };

        AppConfig normalized = legacy.NormalizeProfiles();

        foreach (FanProfileConfig profile in normalized.Profiles)
        {
            Check.True(profile.PowerLimit is not null, "迁移后方案应有 PL 设置");
            Check.Close(28, profile.PowerLimit!.Pl1Watts, 0.001, "迁移 PL1");
            Check.True(profile.PowerLimit!.Locked, "迁移锁定");
            Check.True(profile.BatteryCharge!.Enabled, "迁移电池开关");
            Check.Equal(85, profile.BatteryCharge!.LimitPercent, "迁移电池上限");
        }

        Check.True(legacy.Profiles[0].PowerLimit is null, "不应修改原配置");
        Check.True(normalized.Profiles[0].BatteryCharge is not null, "规范化不应丢电池设置");
    }

    [Test]
    public static void ProfileContent_LoadMigratesLegacyJsonProfiles()
    {
        string directory = Path.Combine(Path.GetTempPath(), "fancontrol-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            string path = Path.Combine(directory, "config.json");
            File.WriteAllText(
                path,
                "{\"SchemaVersion\":1,\"ActiveProfile\":\"balanced\",\"Profiles\":[{\"Id\":\"balanced\",\"Name\":\"平衡\"," +
                "\"Curve\":[{\"Celsius\":40,\"Rpm\":1500},{\"Celsius\":100,\"Rpm\":7163}],\"Kind\":\"curve\"}]," +
                "\"Control\":{},\"PowerLimit\":{\"Pl1Watts\":28,\"Pl2Watts\":40,\"DurationSeconds\":8,\"Locked\":true}," +
                "\"BatteryCharge\":{\"Enabled\":true,\"LimitPercent\":85}}");

            ConfigLoadResult loaded = new JsonConfigStore(path).Load();

            Check.True(loaded.Warning is null, loaded.Warning?.ToString() ?? "旧配置应可读取");
            FanProfileConfig profile = loaded.Config.Profiles[0];
            Check.Close(28, profile.PowerLimit!.Pl1Watts, 0.001, "旧配置 PL1 迁入方案");
            Check.True(profile.PowerLimit!.Locked, "旧配置锁定迁入方案");
            Check.True(profile.BatteryCharge!.Enabled, "旧配置电池开关迁入方案");
            Check.Equal(85, profile.BatteryCharge!.LimitPercent, "旧配置电池上限迁入方案");
        }
        finally
        {
            try
            {
                Directory.Delete(directory, true);
            }
            catch
            {
                // 清理失败不影响结果
            }
        }
    }

    [Test]
    public static void ProfileContent_SaveLoad_RoundTripsPerProfileSettings()
    {
        string directory = Path.Combine(Path.GetTempPath(), "fancontrol-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            string path = Path.Combine(directory, "config.json");
            JsonConfigStore store = new(path);
            AppConfig config = AppConfig.CreateDefault().NormalizeProfiles();
            List<FanProfileConfig> profiles = new(config.Profiles);
            profiles[0] = profiles[0] with
            {
                PowerLimit = new PowerLimitSettingsConfig { Pl1Watts = 26, Pl2Watts = 36, DurationSeconds = 8, Locked = true },
                BatteryCharge = new BatteryChargeSettingsConfig { Enabled = true, LimitPercent = 86 },
            };
            config = (config with { Profiles = profiles }).NormalizeProfiles();

            Check.True(store.Save(config).IsOk, "保存应成功");
            ConfigLoadResult loaded = store.Load();

            Check.True(loaded.Warning is null, "读取不应有警告");
            FanProfileConfig profile = loaded.Config.Profiles.First(p => p.Id == "balanced");
            Check.Close(26, profile.PowerLimit!.Pl1Watts, 0.001, "方案 PL1 往返");
            Check.True(profile.PowerLimit!.Locked, "方案锁定往返");
            Check.True(profile.BatteryCharge!.Enabled, "方案电池开关往返");
            Check.Equal(86, profile.BatteryCharge!.LimitPercent, "方案电池上限往返");
        }
        finally
        {
            try
            {
                Directory.Delete(directory, true);
            }
            catch
            {
                // 清理失败不影响结果
            }
        }
    }
}
