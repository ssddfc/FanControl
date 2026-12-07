using System.Diagnostics;
using FanControl.Abstractions;
using FanControl.Drivers.Config;

namespace FanControl.App;

/// <summary>托盘界面：状态、方案切换、恢复自动、开机自启、打开配置、退出。</summary>
internal sealed class TrayApp : IDisposable
{
    private readonly RuntimeController _runtime;
    private readonly NotifyIcon _icon;
    private readonly ContextMenuStrip _menu;
    private readonly System.Windows.Forms.Timer _timer;
    private readonly ToolStripMenuItem _statusItem;
    private readonly ToolStripMenuItem _profilesItem;
    private readonly ToolStripMenuItem _autoItem;
    private readonly ToolStripMenuItem _autostartItem;
    private StatusForm? _statusForm;

    public TrayApp(RuntimeController runtime, ConfigLoadResult loaded, bool started)
    {
        _runtime = runtime;

        _menu = new ContextMenuStrip();
        _statusItem = new ToolStripMenuItem("状态") { Enabled = true };
        _statusItem.Click += (_, _) => ShowStatus();
        _menu.Items.Add(_statusItem);
        _menu.Items.Add(new ToolStripSeparator());

        _profilesItem = new ToolStripMenuItem("方案");
        foreach (FanProfileConfig profile in runtime.Config.Profiles)
        {
            ToolStripMenuItem item = new(profile.Name) { Tag = profile.Id };
            item.Click += (_, _) =>
            {
                runtime.StartProfile(profile.Id);
                Refresh();
            };
            _profilesItem.DropDownItems.Add(item);
        }

        _menu.Items.Add(_profilesItem);

        _autoItem = new ToolStripMenuItem("恢复自动");
        _autoItem.Click += (_, _) =>
        {
            runtime.RestoreAuto();
            Refresh();
        };
        _menu.Items.Add(_autoItem);

        _autostartItem = new ToolStripMenuItem("开机自启") { CheckOnClick = true, Checked = AutoStart.IsEnabled() };
        _autostartItem.Click += (_, _) =>
        {
            string executable = Environment.ProcessPath ?? string.Empty;
            if (_autostartItem.Checked)
            {
                if (!AutoStart.Enable(executable))
                {
                    _autostartItem.Checked = false;
                }
            }
            else
            {
                AutoStart.Disable();
            }
        };
        _menu.Items.Add(_autostartItem);

        _menu.Items.Add(new ToolStripSeparator());

        ToolStripMenuItem openConfig = new("打开配置目录");
        openConfig.Click += (_, _) =>
        {
            string folder = Path.GetDirectoryName(JsonConfigStore.DefaultPath) ?? ".";
            Process.Start(new ProcessStartInfo("explorer.exe", $"\"{folder}\"") { UseShellExecute = true });
        };
        _menu.Items.Add(openConfig);

        ToolStripMenuItem exit = new("退出");
        exit.Click += (_, _) => Application.Exit();
        _menu.Items.Add(exit);

        _icon = new NotifyIcon
        {
            Icon = LoadAppIcon(),
            Text = "FanControl",
            Visible = true,
            ContextMenuStrip = _menu,
        };

        _icon.DoubleClick += (_, _) => ShowStatus();

        if (!started)
        {
            _icon.BalloonTipTitle = "FanControl";
            _icon.BalloonTipText = runtime.Status;
            _icon.ShowBalloonTip(3000);
        }

        _timer = new System.Windows.Forms.Timer { Interval = 1000 };
        _timer.Tick += (_, _) => Refresh();
        _timer.Start();
        Refresh();
    }

    public void Dispose()
    {
        _timer.Stop();
        _timer.Dispose();
        _statusForm?.Dispose();
        _icon.Visible = false;
        _icon.Dispose();
        _menu.Dispose();
    }

    private static Icon LoadAppIcon()
    {
        string? executable = Environment.ProcessPath;
        if (executable is not null)
        {
            Icon? extracted = Icon.ExtractAssociatedIcon(executable);
            if (extracted is not null)
            {
                return extracted;
            }
        }

        return SystemIcons.Shield;
    }

    private void ShowStatus()
    {
        if (_statusForm is null || _statusForm.IsDisposed)
        {
            _statusForm = new StatusForm(_runtime);
        }

        _statusForm.Show();
        _statusForm.BringToFront();
    }

    private void Refresh()
    {
        SystemSnapshot snapshot = _runtime.Snapshot;
        string target = snapshot.TargetFan0Rpm is { } t ? $" → {t}" : string.Empty;
        string text = $"{snapshot.State}  {snapshot.CpuCelsius:0}°C  {snapshot.Fan0Rpm} RPM{target}";

        _statusItem.Text = text;
        _icon.Text = text.Length > 63 ? text[..63] : text;

        foreach (ToolStripMenuItem item in _profilesItem.DropDownItems)
        {
            item.Checked = item.Tag as string == _runtime.ActiveProfile;
        }

        _autoItem.Enabled = _runtime.ActiveProfile is not null;
    }
}
