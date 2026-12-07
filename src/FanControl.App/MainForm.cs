using FanControl.Abstractions;
using FanControl.App.Ui;
using FanControl.Domain;
using FanControl.Drivers.Config;

namespace FanControl.App;

/// <summary>卡片化主窗口：状态卡 + 可交互曲线卡；窄窗口自动改为上下布局。</summary>
internal sealed class MainForm : Form
{
    private readonly RuntimeController _runtime;
    private readonly JsonConfigStore _store;
    private readonly ComboBox _profiles = new();
    private readonly Label _statusText = new();
    private readonly CardPanel _statusCard = new();
    private readonly CardPanel _curveCard = new();
    private readonly CurveEditor _editor = new();
    private readonly System.Windows.Forms.Timer _liveTimer;
    private readonly Label _hint = new();
    private readonly Label _applyState = new();
    private readonly Label _title = new();

    private AppConfig _config;
    private string _editingProfile;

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
        ClientSize = new Size(940, 620);
        MinimumSize = new Size(620, 480);
        StartPosition = FormStartPosition.CenterScreen;
        DoubleBuffered = true;

        BuildHeader();
        BuildStatusCard();
        BuildCurveCard();

        Controls.Add(_statusCard);
        Controls.Add(_curveCard);

        _liveTimer = new System.Windows.Forms.Timer { Interval = 1000 };
        _liveTimer.Tick += (_, _) => RefreshLive();
        _liveTimer.Start();

        LoadProfileIntoEditor(_editingProfile);
        Relayout();
        RefreshLive();
    }

    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        Relayout();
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

    private void BuildHeader()
    {
        _title.Text = "FanControl";
        _title.Font = new Font("Microsoft YaHei UI", 15F, FontStyle.Bold);
        _title.AutoSize = true;
        _title.ForeColor = Color.FromArgb(30, 32, 38);
        Controls.Add(_title);

        _profiles.DropDownStyle = ComboBoxStyle.DropDownList;
        _profiles.Width = 150;
        foreach (FanProfileConfig profile in _config.Profiles)
        {
            _profiles.Items.Add(profile.Name);
        }

        _profiles.SelectedIndex = Math.Max(0, _config.Profiles.FindIndex(p => p.Id == _config.ActiveProfile));
        _profiles.SelectedIndexChanged += (_, _) =>
        {
            if (_profiles.SelectedIndex >= 0)
            {
                _editingProfile = _config.Profiles[_profiles.SelectedIndex].Id;
                LoadProfileIntoEditor(_editingProfile);
                _applyState.Text = "已切换方案（未应用）";
            }
        };

        Controls.Add(_profiles);
    }

    private void BuildStatusCard()
    {
        _statusText.AutoSize = true;
        _statusText.MaximumSize = new Size(320, 0);
        _statusText.Margin = new Padding(0, 0, 0, 8);

        FlowLayoutPanel flow = new()
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoSize = false,
        };
        flow.Controls.Add(_statusText);

        _statusCard.Controls.Add(flow);
        _statusCard.Padding = new Padding(18);
    }

    private void BuildCurveCard()
    {
        Label title = new()
        {
            Text = "风扇曲线",
            Font = new Font("Microsoft YaHei UI", 11F, FontStyle.Bold),
            AutoSize = true,
            Location = new Point(18, 14),
            ForeColor = Color.FromArgb(30, 32, 38),
        };

        _hint.Text = "点击添加 · 拖动调整 · 右键删除 · 悬停看坐标";
        _hint.AutoSize = true;
        _hint.ForeColor = Color.FromArgb(120, 122, 132);

        Button apply = new() { Text = "应用", Width = 76, Height = 28 };
        Button revert = new() { Text = "撤销", Width = 76, Height = 28 };
        Button auto = new() { Text = "恢复自动", Width = 92, Height = 28 };

        apply.Click += (_, _) => ApplyEditedCurve();
        revert.Click += (_, _) =>
        {
            LoadProfileIntoEditor(_editingProfile);
            _applyState.Text = "已撤销未应用的修改";
        };
        auto.Click += (_, _) =>
        {
            _runtime.RestoreAuto();
            _applyState.Text = "已恢复自动，曲线暂停";
            RefreshLive();
        };

        FlowLayoutPanel buttons = new()
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            Padding = new Padding(0, 4, 0, 0),
        };
        buttons.Controls.Add(auto);
        buttons.Controls.Add(revert);
        buttons.Controls.Add(apply);

        _applyState.AutoSize = true;
        _applyState.ForeColor = Color.FromArgb(110, 112, 122);
        _applyState.Text = string.Empty;

        _editor.Dock = DockStyle.Fill;
        _editor.PointsChanged += (_, _) => _applyState.Text = "有未应用的修改";

        Panel footer = new() { Dock = DockStyle.Bottom, Height = 40 };
        footer.Controls.Add(buttons);
        footer.Controls.Add(_applyState);

        Panel head = new() { Dock = DockStyle.Top, Height = 58 };
        head.Controls.Add(title);
        head.Controls.Add(_hint);

        _curveCard.Controls.Add(_editor);
        _curveCard.Controls.Add(footer);
        _curveCard.Controls.Add(head);
        _curveCard.Padding = new Padding(10, 6, 10, 6);
    }

    private void Relayout()
    {
        if (Width <= 0 || Height <= 0)
        {
            return;
        }

        int pad = LogicalToDeviceUnits(16);
        int header = LogicalToDeviceUnits(48);
        int gap = LogicalToDeviceUnits(14);
        int width = ClientSize.Width;
        int height = ClientSize.Height;

        _title.Location = new Point(pad, LogicalToDeviceUnits(10));
        _profiles.Location = new Point(width - _profiles.Width - pad, LogicalToDeviceUnits(16));
        _hint.Location = new Point(LogicalToDeviceUnits(18) + TextRenderer.MeasureText("风扇曲线", new Font("Microsoft YaHei UI", 11F, FontStyle.Bold)).Width + 10, LogicalToDeviceUnits(18));

        bool wide = width >= LogicalToDeviceUnits(820);
        if (wide)
        {
            int statusWidth = LogicalToDeviceUnits(300);
            _statusCard.Bounds = new Rectangle(pad, header, statusWidth, height - header - pad);
            _curveCard.Bounds = new Rectangle(pad + statusWidth + gap, header, width - statusWidth - gap - pad * 2, height - header - pad);
        }
        else
        {
            int statusHeight = LogicalToDeviceUnits(176);
            _statusCard.Bounds = new Rectangle(pad, header, width - pad * 2, statusHeight);
            _curveCard.Bounds = new Rectangle(pad, header + statusHeight + gap, width - pad * 2, height - header - statusHeight - gap - pad);
        }

        _hint.Location = new Point(LogicalToDeviceUnits(20) + LogicalToDeviceUnits(64), LogicalToDeviceUnits(20));
    }

    private void RefreshLive()
    {
        SystemSnapshot snapshot = _runtime.Snapshot;
        string profile = _runtime.ActiveProfile ?? "未控制";
        _statusText.Text =
            $"状态：{snapshot.State}（{profile}）\n" +
            $"CPU：{(snapshot.CpuCelsius is { } c ? $"{c:0.0} °C" : "-")}\n" +
            $"风扇：{(snapshot.Fan0Rpm?.ToString() ?? "-")} / {(snapshot.Fan1Rpm?.ToString() ?? "-")} RPM\n" +
            $"目标：{(snapshot.TargetFan0Rpm?.ToString() ?? "-")} / {(snapshot.TargetFan1Rpm?.ToString() ?? "-")} RPM\n" +
            $"EC 模式：{(snapshot.EcMode is { } m ? $"0x{m:X2}" : "-")}";

        if (snapshot.CpuCelsius is { } celsius)
        {
            _editor.SetLive(celsius, snapshot.TargetFan0Rpm);
        }
    }

    private void LoadProfileIntoEditor(string profileId)
    {
        FanProfileConfig? profile = _config.Profiles.FirstOrDefault(p => p.Id == profileId);
        if (profile is null)
        {
            return;
        }

        _editor.SetPoints(profile.Curve);
        _applyState.Text = string.Empty;
    }

    private void ApplyEditedCurve()
    {
        List<FanCurvePointConfig> points = _editor.GetPoints().ToList();
        bool ok = FanCurve.TryCreate(
            points.Select(p => new FanCurvePoint(p.Celsius, p.Rpm)),
            out _,
            out string? error);

        if (!ok)
        {
            _applyState.Text = "曲线无效：" + error;
            return;
        }

        int index = _config.Profiles.FindIndex(p => p.Id == _editingProfile);
        if (index < 0)
        {
            _applyState.Text = "找不到方案";
            return;
        }

        List<FanProfileConfig> profiles = new(_config.Profiles);
        profiles[index] = profiles[index] with { Curve = points };
        AppConfig updated = _config with { Profiles = profiles };

        Result<Unit> saved = _store.Save(updated);
        if (!saved.IsOk)
        {
            _applyState.Text = "保存失败：" + saved.Error!.Message;
            return;
        }

        _config = updated;
        if (_editingProfile == _runtime.ActiveProfile)
        {
            bool started = _runtime.StartProfile(_editingProfile);
            _applyState.Text = started ? "已应用并热更新" : "已保存，重启控制失败：" + _runtime.Status;
        }
        else
        {
            _applyState.Text = "已保存（该方案未激活）";
        }

        RefreshLive();
    }
}
