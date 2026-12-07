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
    private readonly System.Windows.Forms.Timer _liveTimer;
    private bool _syncing;
    private string _lastLoggedState = string.Empty;

    private readonly TableLayoutPanel _root = new();
    private readonly TableLayoutPanel _header = new();
    private readonly TableLayoutPanel _wideBody = new();
    private readonly TableLayoutPanel _narrowBody = new();
    private readonly TableLayoutPanel _leftStack = new();
    private readonly Panel _content = new();
    private bool? _wide;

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

        _liveTimer = new System.Windows.Forms.Timer { Interval = 1000 };
        _liveTimer.Tick += (_, _) => RefreshLive();
        _liveTimer.Start();

        LoadProfileIntoEditor(_editingProfile);
        AddLog("界面已加载");
        RefreshLive();
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        ApplyBreakpoint(force: true);
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        if (IsHandleCreated)
        {
            if (_wide == false)
            {
                _root.Width = ClientSize.Width - (VerticalScroll.Visible ? SystemInformation.VerticalScrollBarWidth : 0);
            }

            ApplyBreakpoint(force: false);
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

        _liveTimer.Stop();
        _liveTimer.Dispose();
        base.OnFormClosing(e);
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

        _header.Dock = DockStyle.Fill;
        _header.AutoSize = true;
        _header.ColumnCount = 4;
        _header.RowCount = 1;
        _header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        _header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        _header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        _header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        _header.Margin = new Padding(LogicalToDeviceUnits(16), LogicalToDeviceUnits(12), LogicalToDeviceUnits(16), LogicalToDeviceUnits(4));

        _title.Margin = new Padding(0, 0, LogicalToDeviceUnits(18), 0);
        _enableCheck.Anchor = AnchorStyles.Left;
        _profiles.Anchor = AnchorStyles.Right;

        _header.Controls.Add(_title, 0, 0);
        _header.Controls.Add(_enableCheck, 1, 0);
        _header.Controls.Add(new Panel { Dock = DockStyle.Fill }, 2, 0);
        _header.Controls.Add(_profiles, 3, 0);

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
        _leftStack.RowStyles.Add(new RowStyle(SizeType.Percent, 34));
        _leftStack.RowStyles.Add(new RowStyle(SizeType.Percent, 30));
        _leftStack.RowStyles.Add(new RowStyle(SizeType.Percent, 36));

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
        bool wide = ClientSize.Width / scale >= 820;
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
            _statusCard.MinimumSize = new Size(0, LogicalToDeviceUnits(170));
            _curveCard.MinimumSize = new Size(0, LogicalToDeviceUnits(300));
            _powerCard.MinimumSize = new Size(0, LogicalToDeviceUnits(210));
            _logCard.MinimumSize = new Size(0, LogicalToDeviceUnits(150));
        }

        ResumeLayout(true);
        PerformLayout();
    }

    private void RefreshLive()
    {
        SystemSnapshot snapshot = _runtime.Snapshot;
        string state = snapshot.State.ToString();
        string profile = _runtime.ActiveProfile ?? "未控制";

        _statusText.Text =
            $"状态：{state}\n" +
            $"方案：{profile}\n" +
            $"CPU：{(snapshot.CpuCelsius is { } c ? $"{c:0.0} °C" : "-")}\n" +
            $"风扇：{(snapshot.Fan0Rpm?.ToString() ?? "-")} / {(snapshot.Fan1Rpm?.ToString() ?? "-")} RPM\n" +
            $"目标：{(snapshot.TargetFan0Rpm?.ToString() ?? "-")} / {(snapshot.TargetFan1Rpm?.ToString() ?? "-")} RPM\n" +
            $"EC 模式：{(snapshot.EcMode is { } m ? $"0x{m:X2}" : "-")}";

        if (snapshot.CpuCelsius is { } celsius)
        {
            _editor.SetLive(celsius, snapshot.TargetFan0Rpm);
        }

        _syncing = true;
        _enableCheck.Checked = _runtime.ActiveProfile is not null;
        _syncing = false;

        if (state != _lastLoggedState && _lastLoggedState.Length > 0)
        {
            AddLog($"状态变为 {state}：{snapshot.Message ?? "无消息"}");
        }

        _lastLoggedState = state;

        if (snapshot.Message is not null && state is "Degraded" or "SafeMode")
        {
            AddLog(snapshot.Message);
        }
    }

    private void ToggleEnableView(bool enabled)
    {
        if (_syncing)
        {
            return;
        }

        if (enabled)
        {
            bool started = _runtime.StartProfile(_editingProfile);
            AddLog(started ? $"已启用风扇控制：{_editingProfile}" : "启用失败：" + _runtime.Status);
        }
        else
        {
            _runtime.RestoreAuto();
            AddLog("已停用风扇控制，恢复固件自动");
        }

        RefreshLive();
    }
}
