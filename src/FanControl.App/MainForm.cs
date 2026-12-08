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

        Text = "FanControl";
        Icon = Icon.ExtractAssociatedIcon(Environment.ProcessPath ?? string.Empty);
        BackColor = Color.FromArgb(244, 245, 247);
        Font = new Font("Microsoft YaHei UI", 9F);
        AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(980, 680);
        MinimumSize = new Size(560, 480);
        StartPosition = FormStartPosition.CenterScreen;

        BuildHeader();
        BuildStatusCard();
        BuildCurveCard();
        BuildPowerCard();
        BuildLogCard();
        BuildLayout();

        _liveTimer.Interval = 1000;
        _liveTimer.Tick += (_, _) => RefreshLive();
        _liveTimer.Start();

        LoadProfileIntoEditor(_editingProfile);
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
        if (IsHandleCreated)
        {
            ApplyBreakpoint(force: false);
            UpdateNarrowWidth();
        }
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

    private void BuildLayout()
    {
        _root.Dock = DockStyle.Fill;
        _root.ColumnCount = 1;
        _root.RowCount = 2;
        _root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        _root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        _root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        _root.Padding = Padding.Empty;

        foreach (Control card in new Control[] { _statusCard, _curveCard, _powerCard, _logCard })
        {
            card.Dock = DockStyle.Fill;
            card.Margin = new Padding(LogicalToDeviceUnits(6));
        }

        _wideBody.Dock = DockStyle.Fill;
        _wideBody.ColumnCount = 2;
        _wideBody.RowCount = 1;
        _wideBody.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 36));
        _wideBody.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 64));
        _wideBody.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        _leftStack.Dock = DockStyle.Fill;
        _leftStack.ColumnCount = 1;
        _leftStack.RowCount = 3;
        _leftStack.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        _leftStack.RowStyles.Add(new RowStyle(SizeType.Absolute, LogicalToDeviceUnits(200)));
        _leftStack.RowStyles.Add(new RowStyle(SizeType.Absolute, LogicalToDeviceUnits(210)));
        _leftStack.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        _narrowBody.Dock = DockStyle.Fill;
        _narrowBody.ColumnCount = 1;
        _narrowBody.RowCount = 4;
        _narrowBody.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        for (int i = 0; i < 4; i++)
        {
            _narrowBody.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        }

        _narrowBody.AutoSize = true;
        _narrowBody.AutoSizeMode = AutoSizeMode.GrowAndShrink;

        _content.Dock = DockStyle.Fill;
        _content.Padding = new Padding(LogicalToDeviceUnits(10));
        _content.AutoSize = true;
        _content.AutoSizeMode = AutoSizeMode.GrowAndShrink;
        _content.Controls.Add(_wideBody);
        _content.Controls.Add(_narrowBody);

        _root.Controls.Add(_header, 0, 0);
        _root.Controls.Add(_content, 0, 1);
        Controls.Add(_root);
    }

    private void ApplyBreakpoint(bool force)
    {
        double scale = DeviceDpi / 96.0;
        bool wide = ClientSize.Width / scale >= 720;
        if (!force && _wide == wide)
        {
            return;
        }

        _wide = wide;
        SuspendLayout();
        _wideBody.Visible = wide;
        _narrowBody.Visible = !wide;
        _wideBody.Controls.Clear();
        _narrowBody.Controls.Clear();
        _leftStack.Controls.Clear();

        if (wide)
        {
            _leftStack.Controls.Add(_statusCard, 0, 0);
            _leftStack.Controls.Add(_powerCard, 0, 1);
            _leftStack.Controls.Add(_logCard, 0, 2);
            _wideBody.Controls.Add(_leftStack, 0, 0);
            _wideBody.Controls.Add(_curveCard, 1, 0);
        }
        else
        {
            _narrowBody.Controls.Add(_statusCard, 0, 0);
            _narrowBody.Controls.Add(_curveCard, 0, 1);
            _narrowBody.Controls.Add(_powerCard, 0, 2);
            _narrowBody.Controls.Add(_logCard, 0, 3);
        }

        if (wide)
        {
            AutoScroll = false;
            _root.Dock = DockStyle.Fill;
            _root.AutoSize = false;
            _root.MinimumSize = Size.Empty;
            _root.MaximumSize = Size.Empty;
            _root.RowStyles[1] = new RowStyle(SizeType.Percent, 100);
            _content.Dock = DockStyle.Fill;
            _content.AutoSize = false;
            _content.AutoSizeMode = AutoSizeMode.GrowOnly;
            foreach (Control card in new Control[] { _statusCard, _curveCard, _powerCard, _logCard })
            {
                card.MinimumSize = Size.Empty;
            }
        }
        else
        {
            AutoScroll = true;
            _root.Dock = DockStyle.Top;
            _root.AutoSize = true;
            _root.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            _root.RowStyles[1] = new RowStyle(SizeType.AutoSize);
            _content.Dock = DockStyle.Top;
            _content.AutoSize = true;
            _content.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            _statusCard.MinimumSize = new Size(0, LogicalToDeviceUnits(180));
            _curveCard.MinimumSize = new Size(0, LogicalToDeviceUnits(300));
            _powerCard.MinimumSize = new Size(0, LogicalToDeviceUnits(210));
            _logCard.MinimumSize = new Size(0, LogicalToDeviceUnits(150));
        }

        SetPowerFieldWidth(wide);
        ResumeLayout(true);
        PerformLayout();

        if (!wide)
        {
            UpdateNarrowWidth();
        }
    }

    /// <summary>
    /// 窄屏下把根容器宽度钉在可视宽度（AutoSize 只负责高度），
    /// 否则内容的首选宽度会让根容器宽于窗口，出现横向滚动/右侧裁切。
    /// </summary>
    private void UpdateNarrowWidth()
    {
        if (_wide != false)
        {
            return;
        }

        int scrollbar = SystemInformation.VerticalScrollBarWidth;
        int width = Math.Max(LogicalToDeviceUnits(320), ClientSize.Width - scrollbar);
        Size fixedWidth = new(width, 0);
        if (_root.MinimumSize != fixedWidth)
        {
            SuspendLayout();
            _root.MinimumSize = fixedWidth;
            _root.MaximumSize = fixedWidth;
            ResumeLayout(true);
            PerformLayout();
        }
    }

    private void SetPowerFieldWidth(bool wide)
    {
        int width = LogicalToDeviceUnits(wide ? 96 : 140);
        _pl1.Width = width;
        _pl2.Width = width;
        _plSeconds.Width = width;
    }
}
