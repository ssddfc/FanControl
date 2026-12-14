using System.Drawing;
using System.Drawing.Imaging;
using System.Reflection;
using System.Text;
using FanControl.Abstractions;
using FanControl.App;
using FanControl.Drivers.Config;

namespace FanControl.Tests;

/// <summary>
/// 仅当设置 FC_UI_SNAPSHOT=&lt;目录&gt; 时运行：把主窗口（窄屏/宽屏/固定转速）与方案管理框
/// 渲染成 PNG，并输出控件边界清单，供人工检查排版。默认测试路径不做任何事，也不产生文件。
/// 用法：$env:FC_UI_SNAPSHOT="artifacts\ui-review"; .\build\verify.ps1
/// </summary>
public static class UiSnapshotTests
{
    [Test]
    public static void Ui_RendersSnapshots_WhenRequested()
    {
        string? directory = Environment.GetEnvironmentVariable("FC_UI_SNAPSHOT");
        if (string.IsNullOrWhiteSpace(directory))
        {
            return;
        }

        string root = Path.IsPathRooted(directory)
            ? directory
            : Path.Combine(Directory.GetCurrentDirectory(), directory);
        Directory.CreateDirectory(root);

        RunInSta(() =>
        {
            AppConfig curveConfig = AppConfig.CreateDefault();
            using (RuntimeController runtime = new(curveConfig))
            using (MainForm form = new(runtime, new ConfigLoadResult(curveConfig, null)))
            {
                Capture(form, 560, 720, Path.Combine(root, "01-narrow-curve.png"), Path.Combine(root, "01-narrow-curve.bounds.txt"));
                Capture(form, 1120, 780, Path.Combine(root, "02-wide-curve.png"), Path.Combine(root, "02-wide-curve.bounds.txt"));
                Capture(form, 900, 780, Path.Combine(root, "03-mid-curve.png"), Path.Combine(root, "03-mid-curve.bounds.txt"));

                MakeDirty(form);
                Capture(form, 1120, 780, Path.Combine(root, "07-wide-dirty.png"), Path.Combine(root, "07-wide-dirty.bounds.txt"));
                ForceCardHover(form);
                Capture(form, 1120, 780, Path.Combine(root, "08-wide-hover.png"), Path.Combine(root, "08-wide-hover.bounds.txt"));
            }

            AppConfig fixedConfig = WithFixedProfile();
            using (RuntimeController runtime = new(fixedConfig))
            using (MainForm form = new(runtime, new ConfigLoadResult(fixedConfig, null)))
            {
                Capture(form, 560, 720, Path.Combine(root, "04-narrow-fixed.png"), Path.Combine(root, "04-narrow-fixed.bounds.txt"));
                Capture(form, 1120, 780, Path.Combine(root, "05-wide-fixed.png"), Path.Combine(root, "05-wide-fixed.bounds.txt"));
            }

            using ProfileManagerForm dialog = new(fixedConfig, _ => Result<Unit>.Ok(Unit.Value));
            dialog.StartPosition = FormStartPosition.Manual;
            dialog.Location = new Point(-10000, 0);
            dialog.Show();
            Application.DoEvents();
            CaptureControl(dialog.Controls[0], Path.Combine(root, "06-profile-manager.png"), Path.Combine(root, "06-profile-manager.bounds.txt"));
            dialog.Hide();
        });
    }

    private static AppConfig WithFixedProfile()
    {
        AppConfig config = AppConfig.CreateDefault();
        List<FanProfileConfig> profiles = new(config.Profiles)
        {
            new("fixed-1", "固定 2500", new List<FanCurvePointConfig>())
            {
                Kind = ProfileKinds.Fixed,
                FixedRpm = 2500,
            },
        };

        return config with { Profiles = profiles, ActiveProfile = "fixed-1" };
    }

    private static void MakeDirty(MainForm form)
    {
        // 改一个 PL 值，走真实 ValueChanged → MarkDirty 路径，用于检查「应用全部」的可用状态。
        FieldInfo? field = typeof(MainForm).GetField("_pl1", BindingFlags.Instance | BindingFlags.NonPublic);
        if (field?.GetValue(form) is NumericUpDown pl1)
        {
            pl1.Value = Math.Min(pl1.Maximum, pl1.Value + 1);
        }
    }

    /// <summary>只用于快照：把卡片置于悬停抬升状态（真实鼠标悬停时由 CardPanel 自己驱动）。</summary>
    private static void ForceCardHover(MainForm form)
    {
        foreach (Control control in Descendants(form))
        {
            if (control.GetType().Name != "CardPanel")
            {
                continue;
            }

            Type type = control.GetType();
            FieldInfo? hover = type.GetField("_hover", BindingFlags.Instance | BindingFlags.NonPublic);
            FieldInfo? target = type.GetField("_elevationTarget", BindingFlags.Instance | BindingFlags.NonPublic);
            FieldInfo? elevation = type.GetField("_elevation", BindingFlags.Instance | BindingFlags.NonPublic);
            if (target is null || elevation is null)
            {
                continue;
            }

            hover?.SetValue(control, true);
            target.SetValue(control, 1f);
            elevation.SetValue(control, 1f);
            foreach (FieldInfo timerField in type.GetFields(BindingFlags.Instance | BindingFlags.NonPublic))
            {
                if (timerField.FieldType == typeof(System.Windows.Forms.Timer))
                {
                    (timerField.GetValue(control) as System.Windows.Forms.Timer)?.Stop();
                }
            }

            control.Invalidate();
        }
    }

    private static IEnumerable<Control> Descendants(Control root)
    {
        foreach (Control child in root.Controls)
        {
            yield return child;
            foreach (Control grandchild in Descendants(child))
            {
                yield return grandchild;
            }
        }
    }

    private static void Capture(MainForm form, int width, int height, string imagePath, string boundsPath)
    {
        form.StartPosition = FormStartPosition.Manual;
        form.Location = new Point(-10000, 0);
        if (!form.Visible)
        {
            form.Show();
        }

        form.ClientSize = new Size(width, height);
        form.PerformLayout();
        Application.DoEvents();
        Thread.Sleep(100);
        Application.DoEvents();
        form.PerformLayout();

        StringBuilder header = new();
        header.AppendLine(
            $"form client={form.ClientSize} display={form.DisplayRectangle} " +
            $"vscroll={form.VerticalScroll.Visible} hscroll={form.HorizontalScroll.Visible} " +
            $"autoscroll={form.AutoScroll} dpi={form.DeviceDpi}");
        CaptureControl(form.Controls[0], imagePath, boundsPath, header.ToString());
    }

    private static void CaptureControl(Control surface, string imagePath, string boundsPath, string? header = null)
    {
        using Bitmap bitmap = new(surface.Width, surface.Height);
        surface.DrawToBitmap(bitmap, new Rectangle(Point.Empty, surface.Size));
        bitmap.Save(imagePath, ImageFormat.Png);

        StringBuilder dump = new();
        if (header is not null)
        {
            dump.Append(header);
        }

        Dump(surface, dump, 0);
        File.WriteAllText(boundsPath, dump.ToString(), new UTF8Encoding(false));
    }

    private static void Dump(Control control, StringBuilder builder, int depth)
    {
        string text = control.Text.Replace("\r", " ").Replace("\n", "|");
        if (text.Length > 40)
        {
            text = text[..40];
        }

        builder.AppendLine(
            $"{new string(' ', depth * 2)}{control.GetType().Name} " +
            $"bounds={control.Bounds} visible={control.Visible} text=\"{text}\"");

        foreach (Control child in control.Controls)
        {
            Dump(child, builder, depth + 1);
        }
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

        Check.True(thread.Join(TimeSpan.FromSeconds(60)), "UI 快照超时（60 s）");
        Check.True(failure is null, "UI 快照失败：" + failure);
    }
}
