using System.Diagnostics;
using FanControl.Abstractions;
using FanControl.Drivers.Config;

namespace FanControl.App;

/// <summary>托盘界面：状态、方案切换、恢复自动、开机自启、打开配置、退出。</summary>
internal sealed class TrayApp : IDisposable
{
    private readonly RuntimeController _runtime;
    private readonly ConfigLoadResult _loaded;
    private readonly NotifyIcon _icon;
    private readonly ContextMenuStrip _menu;
    private readonly System.Windows.Forms.Timer _timer;
    private readonly ToolStripMenuItem _statusItem;
    private readonly ToolStripMenuItem _profilesItem;
    private readonly ToolStripMenuItem _autoItem;
    private readonly ToolStripMenuItem _autostartItem;
    private MainForm? _mainForm;
    private volatile bool _showRequested;

    public TrayApp(RuntimeController runtime, ConfigLoadResult loaded, bool started, bool showUi = false)
    {
        _runtime = runtime;
        _loaded = loaded;

        _menu = new ContextMenuStrip();
        _statusItem = new ToolStripMenuItem("状态") { Enabled = true };
        _statusItem.Click += (_, _) => ShowMain();
        _menu.Items.Add(_statusItem);
        _menu.Items.Add(new ToolStripSeparator());

        _profilesItem = new ToolStripMenuItem("方案");
        _menu.Items.Add(_profilesItem);
        _runtime.ConfigChanged += RebuildProfileMenu;
        RebuildProfileMenu();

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

        _icon.DoubleClick += (_, _) => ShowMain();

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

        if (showUi)
        {
            ShowMain();
        }
    }

    public void Dispose()
    {
        _runtime.ConfigChanged -= RebuildProfileMenu;
        _timer.Stop();
        _timer.Dispose();
        _mainForm?.Dispose();
        _icon.Visible = false;
        _icon.Dispose();
        _menu.Dispose();
    }

    /// <summary>方案列表变化后重建子菜单；旧项显式释放。</summary>
    private void RebuildProfileMenu()
    {
        while (_profilesItem.DropDownItems.Count > 0)
        {
            ToolStripItem old = _profilesItem.DropDownItems[0];
            _profilesItem.DropDownItems.RemoveAt(0);
            old.Dispose();
        }

        foreach (FanProfileConfig profile in _runtime.Config.Profiles)
        {
            string text = profile.Kind == ProfileKinds.Fixed
                ? $"{profile.Name}（固定 {profile.FixedRpm} RPM）"
                : profile.Name;
            string id = profile.Id;
            ToolStripMenuItem item = new(text) { Tag = id };
            item.Click += (_, _) =>
            {
                (bool ok, string message) = _runtime.ApplyProfileBundle(id);
                if (!ok)
                {
                    _icon.ShowBalloonTip(3000, "FanControl", message, ToolTipIcon.Warning);
                }

                Refresh();
            };
            _profilesItem.DropDownItems.Add(item);
        }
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

    /// <summary>
    /// 由单实例监听线程调用：只置位，不在本线程创建/显示窗口。
    /// 该线程没有消息循环，直接 Show() 会得到一个永远不重绘的白窗口；
    /// 真正的显示交给 UI 线程的每秒定时器（最多延迟 1 秒）。
    /// </summary>
    public void ShowFromOtherInstance() => _showRequested = true;

    private void ShowMain()
    {
        if (_mainForm is null || _mainForm.IsDisposed)
        {
            _mainForm = new MainForm(_runtime, _loaded);
        }

        if (_mainForm.WindowState == FormWindowState.Minimized)
        {
            _mainForm.WindowState = FormWindowState.Normal;
        }

        _mainForm.Show();
        _mainForm.Activate();
        _mainForm.BringToFront();
    }

    private void Refresh()
    {
        if (_showRequested)
        {
            _showRequested = false;
            ShowMain();
        }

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
