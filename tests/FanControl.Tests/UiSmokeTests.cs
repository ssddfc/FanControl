using System.Drawing;
using System.Reflection;
using FanControl.Abstractions;
using FanControl.App;
using FanControl.Drivers.Config;
using FanControl.Domain;

namespace FanControl.Tests;

/// <summary>
/// 无硬件 UI 冒烟：在 STA 线程构造主窗口与方案管理对话框，只验证布局代码不抛异常。
/// 不显示窗口、不触碰驱动，因此可以放进默认测试路径。
/// </summary>
public static class UiSmokeTests
{
    [Test]
    public static void Ui_MainForm_BuildsInBothBreakpoints()
    {
        RunInSta(() =>
        {
            AppConfig config = AppConfig.CreateDefault();
            using RuntimeController runtime = new(config);
            using MainForm form = new(runtime, new ConfigLoadResult(config, null));

            _ = form.Handle;
            form.ClientSize = new Size(560, 720);
            form.PerformLayout();
            form.ClientSize = new Size(1120, 780);
            form.PerformLayout();
        });
    }

    [Test]
    public static void Ui_ProfileManagerForm_Builds()
    {
        RunInSta(() =>
        {
            using ProfileManagerForm dialog = new(
                AppConfig.CreateDefault(),
                _ => Result<Unit>.Ok(Unit.Value));
            _ = dialog.Handle;
            dialog.PerformLayout();
        });
    }

    /// <summary>PL1 输入框上限必须等于 PowerLimitRules.MaxPl1（38 W），不允许 UI 自己写死别的值。</summary>
    [Test]
    public static void Ui_PowerInputs_UsePowerLimitRulesBounds()
    {
        RunInSta(() =>
        {
            AppConfig config = AppConfig.CreateDefault();
            using RuntimeController runtime = new(config);
            using MainForm form = new(runtime, new ConfigLoadResult(config, null));

            Check.Equal((decimal)PowerLimitRules.MaxPl1, PlInput(form, "_pl1").Maximum, "PL1 输入上限");
            Check.Equal((decimal)PowerLimitRules.MinPl1, PlInput(form, "_pl1").Minimum, "PL1 输入下限");
            Check.Equal((decimal)PowerLimitRules.MaxPl2, PlInput(form, "_pl2").Maximum, "PL2 输入上限");
            Check.Equal(
                (decimal)PowerLimitRules.MaxSeconds,
                PlInput(form, "_plSeconds").Maximum,
                "时间窗输入上限");
        });
    }

    private static NumericUpDown PlInput(MainForm form, string fieldName)
    {
        FieldInfo? field = typeof(MainForm).GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
        Check.True(field is not null, "找不到字段 " + fieldName);
        return (NumericUpDown)field!.GetValue(form)!;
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

        Check.True(thread.Join(TimeSpan.FromSeconds(20)), "UI 冒烟测试超时（20 s）");
        Check.True(failure is null, "UI 冒烟失败：" + failure);
    }
}
