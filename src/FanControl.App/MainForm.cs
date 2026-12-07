using FanControl.Abstractions;
using FanControl.App.Ui;
using FanControl.Drivers.Config;

namespace FanControl.App;

/// <summary>卡片化主窗口：状态 / 曲线 / PL / 日志；宽窗左右分栏，窄窗上下堆叠。</summary>
internal sealed partial class MainForm : Form
{
    private readonly RuntimeController _runtime;
    private readonly JsonConfigStore _store;
    private AppConfig _config;
    private string _editingProfile;
    private readonly System.Windows.Forms.Timer _liveTimer;
    private bool _syncing;
    private string _lastLoggedState = string.Empty;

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
        MinimumSize = new Size(640, 560);
        StartPosition = FormStartPosition.CenterScreen;
        DoubleBuffered = true;

        BuildHeader();
        BuildStatusCard();
        BuildCurveCard();
        BuildPowerCard();
        BuildLogCard();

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
        ClampToWorkingArea();
        Relayout();
        BeginInvoke(new Action(Relayout));
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        Relayout();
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

    private void ClampToWorkingArea()
    {
        Rectangle area = Screen.FromControl(this).WorkingArea;
        int width = Math.Min(ClientSize.Width, area.Width - LogicalToDeviceUnits(60));
        int height = Math.Min(ClientSize.Height, area.Height - LogicalToDeviceUnits(60));
        ClientSize = new Size(Math.Max(MinimumSize.Width, width), Math.Max(MinimumSize.Height, height));
    }
    private void Relayout()
    {
        if (Width <= 0 || Height <= 0 || !IsHandleCreated)
        {
            return;
        }

        int pad = LogicalToDeviceUnits(16);
        int gap = LogicalToDeviceUnits(12);
        int header = LogicalToDeviceUnits(52);
        int width = ClientSize.Width;
        int height = ClientSize.Height;

        _title.Location = new Point(pad, LogicalToDeviceUnits(10));
        _enableCheck.Location = new Point(pad + LogicalToDeviceUnits(150), LogicalToDeviceUnits(16));
        _profiles.Location = new Point(width - _profiles.Width - pad, LogicalToDeviceUnits(16));

        double scale = DeviceDpi / 96.0;
        bool wide = width / scale >= 900;
        if (wide)
        {
            int leftWidth = LogicalToDeviceUnits(320);
            int body = height - header - pad;
            int statusHeight = LogicalToDeviceUnits(176);
            int powerHeight = LogicalToDeviceUnits(196);

            _statusCard.Bounds = new Rectangle(pad, header, leftWidth, statusHeight);
            _powerCard.Bounds = new Rectangle(pad, header + statusHeight + gap, leftWidth, powerHeight);
            _logCard.Bounds = new Rectangle(pad, header + statusHeight + powerHeight + gap * 2,
                leftWidth, Math.Max(LogicalToDeviceUnits(120), body - statusHeight - powerHeight - gap * 2));

            int curveX = pad + leftWidth + gap;
            _curveCard.Bounds = new Rectangle(curveX, header, width - curveX - pad, body);
        }
        else
        {
            int y = header;
            int statusHeight = LogicalToDeviceUnits(120);
            _statusCard.Bounds = new Rectangle(pad, y, width - pad * 2, statusHeight);
            y += statusHeight + gap;

            int reserve = LogicalToDeviceUnits(120) + LogicalToDeviceUnits(70) + gap * 2 + pad;
            int curveHeight = Math.Max(LogicalToDeviceUnits(170),
                (int)((height - y - reserve) * 0.58));
            _curveCard.Bounds = new Rectangle(pad, y, width - pad * 2, curveHeight);
            y += curveHeight + gap;

            int powerHeight = LogicalToDeviceUnits(120);
            _powerCard.Bounds = new Rectangle(pad, y, width - pad * 2, powerHeight);
            y += powerHeight + gap;

            _logCard.Bounds = new Rectangle(pad, y, width - pad * 2,
                Math.Max(LogicalToDeviceUnits(70), height - y - pad));
        }

        _statusCard.BringToFront();
        _powerCard.BringToFront();
        _logCard.BringToFront();
        _curveCard.BringToFront();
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

        if (state != _lastLoggedState)
        {
            if (_lastLoggedState.Length > 0)
            {
                AddLog($"状态变为 {state}：{snapshot.Message ?? "无消息"}");
            }

            _lastLoggedState = state;
        }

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
