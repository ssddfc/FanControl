using System.Drawing;
using FanControl.Abstractions;
using FanControl.App;
using FanControl.Drivers.Config;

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
