using System.Reflection;
using FanControl.Abstractions;
using FanControl.App;
using FanControl.App.Ui;
using FanControl.Drivers.Config;

namespace FanControl.Tests;

/// <summary>
/// 无硬件 UI 行为测试：验证「应用全部」的草稿确实同时包含曲线与 PL，
/// 以及改动→撤销后按钮/字段状态恢复。只调用 UI 方法，不启动风扇/写 MSR。
/// </summary>
public static class UiApplyTests
{
    [Test]
    public static void Ui_BuildDraft_CombinesCurveAndPowerLimit()
    {
        RunInSta(() =>
        {
            AppConfig config = AppConfig.CreateDefault();
            using RuntimeController runtime = new(config);
            using MainForm form = new(runtime, new ConfigLoadResult(config, null));
            _ = form.Handle;

            NumericUpDown pl1 = Field<NumericUpDown>(form, "_pl1");
            NumericUpDown pl2 = Field<NumericUpDown>(form, "_pl2");
            NumericUpDown seconds = Field<NumericUpDown>(form, "_plSeconds");
            CheckBox lockBox = Field<CheckBox>(form, "_plLock");
            Button apply = Field<Button>(form, "_applyAllButton");

            pl1.Value = 33;
            pl2.Value = 41;
            seconds.Value = 8;
            lockBox.Checked = true;

            Check.True(apply.Enabled, "改 PL 后「应用全部」应可用");

            MethodInfo? build = typeof(MainForm).GetMethod(
                "BuildDraft", BindingFlags.Instance | BindingFlags.NonPublic);
            Check.True(build is not null, "找不到 BuildDraft");

            object?[] args = { null };
            object? draft = build!.Invoke(form, args);

            Check.True(draft is AppConfig, "BuildDraft 失败：" + args[0]);
            AppConfig composed = (AppConfig)draft!;
            Check.Close(33, composed.PowerLimit.Pl1Watts, 0.001, "草稿 PL1");
            Check.Close(41, composed.PowerLimit.Pl2Watts, 0.001, "草稿 PL2");
            Check.True(composed.PowerLimit.Locked, "草稿锁定状态");
            Check.Equal(config.ActiveProfile, composed.ActiveProfile, "草稿 ActiveProfile");
            Check.True(
                composed.Profiles.First(p => p.Id == composed.ActiveProfile).Curve.Count >= 2,
                "草稿应包含当前方案曲线");
        });
    }

    [Test]
    public static void Ui_BuildDraft_IncludesBatterySettings()
    {
        RunInSta(() =>
        {
            AppConfig config = AppConfig.CreateDefault();
            using RuntimeController runtime = new(config);
            using MainForm form = new(runtime, new ConfigLoadResult(config, null));
            _ = form.Handle;

            CheckBox batteryEnabled = Field<CheckBox>(form, "_batteryEnabled");
            PercentSlider slider = Field<PercentSlider>(form, "_batterySlider");
            Button apply = Field<Button>(form, "_applyAllButton");

            batteryEnabled.Checked = true;
            slider.Value = 90;
            Check.True(apply.Enabled, "改电池设置后「应用」应可用");

            MethodInfo? build = typeof(MainForm).GetMethod(
                "BuildDraft", BindingFlags.Instance | BindingFlags.NonPublic);
            Check.True(build is not null, "找不到 BuildDraft");
            object?[] args = { null };
            object? draft = build!.Invoke(form, args);

            Check.True(draft is AppConfig, "BuildDraft 失败：" + args[0]);
            AppConfig composed = (AppConfig)draft!;
            FanProfileConfig profile = composed.Profiles.First(p => p.Id == composed.ActiveProfile);
            Check.True(profile.BatteryCharge!.Enabled, "草稿方案电池启用");
            Check.Equal(90, profile.BatteryCharge!.LimitPercent, "草稿方案电池上限");
            Check.True(composed.BatteryCharge.Enabled, "草稿电池全局镜像");
            Check.Equal(90, composed.BatteryCharge.LimitPercent, "草稿电池上限全局镜像");
        });
    }

    [Test]
    public static void Ui_Revert_ReloadsSavedPowerLimit()
    {
        RunInSta(() =>
        {
            AppConfig config = AppConfig.CreateDefault();
            using RuntimeController runtime = new(config);
            using MainForm form = new(runtime, new ConfigLoadResult(config, null));
            _ = form.Handle;

            NumericUpDown pl1 = Field<NumericUpDown>(form, "_pl1");
            Button apply = Field<Button>(form, "_applyAllButton");
            Button revert = Field<Button>(form, "_revertAllButton");

            pl1.Value = 33;
            Check.True(apply.Enabled && revert.Enabled, "有草稿时两个按钮应可用");

            MethodInfo? method = typeof(MainForm).GetMethod(
                "RevertAllFromUi", BindingFlags.Instance | BindingFlags.NonPublic);
            Check.True(method is not null, "找不到 RevertAllFromUi");
            method!.Invoke(form, null);

            Check.True(!apply.Enabled, "撤销后「应用全部」应禁用");
            Check.True(!revert.Enabled, "撤销后「撤销」应禁用");
            Check.Close(
                config.PowerLimit.Pl1Watts,
                (double)pl1.Value,
                0.001,
                "PL1 应恢复为已保存值");
        });
    }

    private static T Field<T>(object target, string name)
    {
        FieldInfo? field = target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);
        Check.True(field is not null, "找不到字段 " + name);
        return (T)field!.GetValue(target)!;
    }

    private static void RunInSta(Action action)
    {
        Exception? failure = null;
        Thread thread = new(() =>
        {
            try
            {
                action();
            }
            catch (Exception ex)
            {
                failure = ex;
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.IsBackground = true;
        thread.Start();

        Check.True(thread.Join(TimeSpan.FromSeconds(20)), "UI 测试超时（20 s）");
        Check.True(failure is null, "UI 测试失败：" + failure);
    }
}
