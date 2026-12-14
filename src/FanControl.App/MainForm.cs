using FanControl.Abstractions;
using FanControl.Drivers.Config;

namespace FanControl.App;

/// <summary>卡片主窗口：预建宽/窄两套网格容器，断点时只搬卡片，不重建样式。</summary>
internal sealed partial class MainForm : Form
{
    private readonly RuntimeController _runtime;
    private readonly JsonConfigStore _store;
    private AppConfig _config;
    private string _editingProfile;
    private readonly System.Windows.Forms.Timer _liveTimer = new();
    private bool _syncing;
    private string _lastLoggedState = string.Empty;

    private readonly TableLayoutPanel _root = new();
    private readonly TableLayoutPanel _header = new();
    private readonly TableLayoutPanel _wideBody = new();
    private readonly TableLayoutPanel _narrowBody = new();
    private readonly TableLayoutPanel _leftStack = new();
    private readonly Panel _content = new();
    private bool? _wide;
    private bool _initialSizingDone;

    public MainForm(RuntimeController runtime, ConfigLoadResult loaded)
    {
        _runtime = runtime;
        _config = loaded.Config;
        _store = new JsonConfigStore(JsonConfigStore.DefaultPath);
        _editingProfile = _config.ActiveProfile;
        _lastRuntimeActive = _runtime.ActiveProfile;

        Text = "FanControl";
        Icon = Icon.ExtractAssociatedIcon(Environment.ProcessPath ?? string.Empty);
        BackColor = Color.FromArgb(244, 245, 247);
        Font = new Font("Microsoft YaHei UI", 9F);
        AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(980, 680);
        MinimumSize = new Size(560, 480);
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Color.FromArgb(243, 244, 247);

        BuildHeader();
        BuildCurveCard();
        BuildPowerCard();
        BuildBatteryCard();
        BuildStatusBar();
        BuildLayout();

        _liveTimer.Interval = 1000;
        _liveTimer.Tick += (_, _) => RefreshLive();
        _liveTimer.Start();

        LoadProfileIntoEditor(_editingProfile);
        LoadLogHistory();
        AddLog("界面已加载");
        if (loaded.Warning is not null)
        {
            AddLog("配置警告：" + loaded.Warning.Message);
        }

        RefreshLive();
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        ApplyBreakpoint(force: true);
        CenterOnWorkingArea();
        RefreshPowerLabels();
    }

    /// <summary>按当前窗口实际尺寸重新居中；高 DPI 下 StartPosition 会按缩放前的尺寸算，导致窗口偏出屏幕。</summary>
    private void CenterOnWorkingArea()
    {
        Rectangle area = Screen.FromControl(this).WorkingArea;
        int x = area.Left + ((area.Width - Width) / 2);
        int y = area.Top + ((area.Height - Height) / 2);

        if (Width > area.Width)
        {
            x = area.Left;
        }

        if (Height > area.Height)
        {
            y = area.Top;
        }

        Location = new Point(x, y);
    }

    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        ApplyInitialDpiSize();
    }

    /// <summary>
    /// 窗口初始尺寸按当前 DPI 放大：代码里的 980×680 是 96 DPI 的逻辑尺寸，
    /// 而控件的边距/字号都走 LogicalToDeviceUnits。200% 屏幕上若直接给 980×680 设备像素，
    /// 窗口只有 490×340 逻辑像素，表头会挤爆、卡片只剩一列。
    /// </summary>
    private void ApplyInitialDpiSize()
    {
        if (_initialSizingDone)
        {
            return;
        }

        _initialSizingDone = true;
        float scale = DeviceDpi / 96f;
        if (Math.Abs(scale - 1f) < 0.01f)
        {
            return;
        }

        ClientSize = new Size(
            (int)Math.Round(980 * scale),
            (int)Math.Round(680 * scale));
        MinimumSize = new Size(
            LogicalToDeviceUnits(560),
            LogicalToDeviceUnits(480));
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        if (IsHandleCreated && WindowState != FormWindowState.Minimized)
        {
            ApplyBreakpoint(force: false);
        }
    }

    protected override void OnDpiChanged(DpiChangedEventArgs e)
    {
        base.OnDpiChanged(e);

        // 切换显示器/缩放后，卡片最小高度与断点都按新 DPI 重算。
        ApplyBreakpoint(force: true);
        PerformLayout();
        _editor.Invalidate();
        AddLog($"DPI 变化：{e.DeviceDpiOld} → {e.DeviceDpiNew}");
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (e.CloseReason == CloseReason.UserClosing)
        {
            e.Cancel = true;
            Hide();
            return;
        }

        base.OnFormClosing(e);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _liveTimer.Stop();
            _liveTimer.Dispose();
        }

        base.Dispose(disposing);
    }
}
