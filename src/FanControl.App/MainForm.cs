using FanControl.Abstractions;
using FanControl.App.Ui;
using FanControl.Drivers.Config;

namespace FanControl.App;

/// <summary>卡片化主窗口：TableLayoutPanel 网格布局，宽屏两列、窄屏单列，矮屏可滚动。</summary>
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
    private readonly TableLayoutPanel _body = new();
    private readonly TableLayoutPanel _leftStack = new();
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
        AutoScroll = true;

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
        _root.Padding = new Padding(LogicalToDeviceUnits(16), LogicalToDeviceUnits(10),
            LogicalToDeviceUnits(16), LogicalToDeviceUnits(16));

        _header.Dock = DockStyle.Fill;
        _header.AutoSize = true;
        _header.ColumnCount = 4;
        _header.RowCount = 1;
        _header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        _header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        _header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        _header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        _header.Margin = new Padding(0, 0, 0, LogicalToDeviceUnits(10));

        _title.Margin = new Padding(0, 0, LogicalToDeviceUnits(18), 0);
        _enableCheck.Margin = new Padding(0, 0, 0, 0);
        _enableCheck.Anchor = AnchorStyles.Left;
        _profiles.Anchor = AnchorStyles.Right;

        _header.Controls.Add(_title, 0, 0);
        _header.Controls.Add(_enableCheck, 1, 0);
        _header.Controls.Add(new Panel { Dock = DockStyle.Fill }, 2, 0);
        _header.Controls.Add(_profiles, 3, 0);

        _body.Dock = DockStyle.Fill;
        _body.ColumnCount = 2;
        _body.RowCount = 1;

        _leftStack.Dock = DockStyle.Fill;
        _leftStack.ColumnCount = 1;
        _leftStack.RowCount = 3;
        _leftStack.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        _leftStack.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        _leftStack.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        _root.Controls.Add(_header, 0, 0);
        _root.Controls.Add(_body, 0, 1);
        Controls.Add(_root);
    }

    private void ApplyBreakpoint(bool force)
    {
        double scale = DeviceDpi / 96.0;
        bool wide = ClientSize.Width / scale >= 900;
        if (!force && _wide == wide)
        {
            return;
        }

        _wide = wide;
        _body.SuspendLayout();
        _body.Controls.Clear();
        _leftStack.Controls.Clear();
        _body.ColumnStyles.Clear();
        _body.RowStyles.Clear();

        if (wide)
        {
            _body.ColumnCount = 2;
            _body.RowCount = 1;
            _body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 36));
            _body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 64));
            _body.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            _leftStack.ColumnCount = 1;
            _leftStack.RowCount = 3;
            _leftStack.RowStyles.Clear();
            _leftStack.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            _leftStack.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            _leftStack.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            _leftStack.Controls.Add(_statusCard, 0, 0);
            _leftStack.Controls.Add(_powerCard, 0, 1);
            _leftStack.Controls.Add(_logCard, 0, 2);
            _body.Controls.Add(_leftStack, 0, 0);
            _body.Controls.Add(_curveCard, 1, 0);
            _body.Margin = Padding.Empty;
        }
        else
        {
            _body.ColumnCount = 1;
            _body.RowCount = 4;
            _body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            _body.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            _body.RowStyles.Add(new RowStyle(SizeType.Percent, 55));
            _body.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            _body.RowStyles.Add(new RowStyle(SizeType.Percent, 45));
            _body.Margin = Padding.Empty;

            _curveCard.MinimumSize = new Size(0, LogicalToDeviceUnits(200));
            _logCard.MinimumSize = new Size(0, LogicalToDeviceUnits(90));

            _body.Controls.Add(_statusCard, 0, 0);
            _body.Controls.Add(_curveCard, 0, 1);
            _body.Controls.Add(_powerCard, 0, 2);
            _body.Controls.Add(_logCard, 0, 3);
        }

        _body.ResumeLayout(true);
        _root.PerformLayout();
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
