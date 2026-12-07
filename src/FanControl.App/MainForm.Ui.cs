using FanControl.Abstractions;
using FanControl.App.Ui;
using FanControl.Drivers;
using FanControl.Drivers.Config;
using FanControl.Domain;

namespace FanControl.App;

internal sealed partial class MainForm
{
    private readonly Label _title = new();
    private readonly CheckBox _enableCheck = new();
    private readonly ComboBox _profiles = new();
    private readonly CardPanel _statusCard = new();
    private readonly Label _statusText = new();
    private readonly CardPanel _curveCard = new();
    private readonly CurveEditor _editor = new();
    private readonly Label _applyState = new();
    private readonly CardPanel _powerCard = new();
    private readonly NumericUpDown _pl1 = new();
    private readonly NumericUpDown _pl2 = new();
    private readonly NumericUpDown _plSeconds = new();
    private readonly Label _plCurrent = new();
    private readonly Label _plState = new();
    private readonly CardPanel _logCard = new();
    private readonly ListBox _logList = new();

    private void BuildHeader()
    {
        _title.Text = "FanControl";
        _title.Font = new Font("Microsoft YaHei UI", 15F, FontStyle.Bold);
        _title.AutoSize = true;
        _title.ForeColor = Color.FromArgb(30, 32, 38);
        Controls.Add(_title);

        _enableCheck.Text = "启用风扇控制";
        _enableCheck.AutoSize = true;
        _enableCheck.CheckedChanged += (_, _) => ToggleEnableView(_enableCheck.Checked);
        Controls.Add(_enableCheck);

        _profiles.DropDownStyle = ComboBoxStyle.DropDownList;
        _profiles.Width = LogicalToDeviceUnits(140);
        foreach (FanProfileConfig profile in _config.Profiles)
        {
            _profiles.Items.Add(profile.Name);
        }

        _profiles.SelectedIndex = Math.Max(0, _config.Profiles.FindIndex(p => p.Id == _config.ActiveProfile));
        _profiles.SelectedIndexChanged += (_, _) =>
        {
            if (_profiles.SelectedIndex < 0)
            {
                return;
            }

            _editingProfile = _config.Profiles[_profiles.SelectedIndex].Id;
            LoadProfileIntoEditor(_editingProfile);
            _applyState.Text = "已切换方案（未应用）";
            AddLog($"切换到方案 {_editingProfile}（未应用）");
        };
        Controls.Add(_profiles);
    }

    private void BuildStatusCard()
    {
        _statusText.AutoSize = true;
        _statusText.MaximumSize = new Size(LogicalToDeviceUnits(300), 0);

        FlowLayoutPanel flow = new()
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
        };
        flow.Controls.Add(_statusText);

        _statusCard.Padding = new Padding(LogicalToDeviceUnits(18));
        _statusCard.Controls.Add(flow);
        Controls.Add(_statusCard);
    }

    private void BuildCurveCard()
    {
        TableLayoutPanel layout = new() { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3 };
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, LogicalToDeviceUnits(44)));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, LogicalToDeviceUnits(40)));

        Panel head = new() { Dock = DockStyle.Fill };
        Label title = new()
        {
            Text = "风扇曲线",
            Font = new Font("Microsoft YaHei UI", 11F, FontStyle.Bold),
            AutoSize = true,
            Location = new Point(0, LogicalToDeviceUnits(6)),
            ForeColor = Color.FromArgb(30, 32, 38),
        };
        Label hint = new()
        {
            Text = "点击添加 · 拖动调整 · 右键删除 · 悬停看坐标 · 虚线为 90°C 温度墙",
            AutoSize = true,
            ForeColor = Color.FromArgb(120, 122, 132),
            Location = new Point(LogicalToDeviceUnits(80), LogicalToDeviceUnits(11)),
        };
        head.Controls.Add(title);
        head.Controls.Add(hint);

        _editor.Dock = DockStyle.Fill;
        _editor.PointsChanged += (_, _) => _applyState.Text = "有未应用的修改";

        Panel footer = new() { Dock = DockStyle.Fill };
        FlowLayoutPanel buttons = new()
        {
            Dock = DockStyle.Right,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            AutoSize = true,
        };

        Button apply = new() { Text = "应用", Width = LogicalToDeviceUnits(72), Height = LogicalToDeviceUnits(28) };
        Button revert = new() { Text = "撤销", Width = LogicalToDeviceUnits(72), Height = LogicalToDeviceUnits(28) };
        apply.Click += (_, _) => ApplyEditedCurve();
        revert.Click += (_, _) =>
        {
            LoadProfileIntoEditor(_editingProfile);
            _applyState.Text = "已撤销未应用的修改";
            AddLog("撤销曲线修改");
        };
        buttons.Controls.Add(apply);
        buttons.Controls.Add(revert);

        _applyState.AutoSize = true;
        _applyState.ForeColor = Color.FromArgb(110, 112, 122);
        _applyState.Location = new Point(LogicalToDeviceUnits(2), LogicalToDeviceUnits(8));
        footer.Controls.Add(buttons);
        footer.Controls.Add(_applyState);

        layout.Controls.Add(head, 0, 0);
        layout.Controls.Add(_editor, 0, 1);
        layout.Controls.Add(footer, 0, 2);

        _curveCard.Padding = new Padding(LogicalToDeviceUnits(14));
        _curveCard.Controls.Add(layout);
        Controls.Add(_curveCard);
    }

    private void BuildPowerCard()
    {
        TableLayoutPanel layout = new() { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 4 };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 34));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, LogicalToDeviceUnits(30)));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, LogicalToDeviceUnits(34)));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, LogicalToDeviceUnits(36)));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        Label title = new()
        {
            Text = "PL 功耗墙",
            Font = new Font("Microsoft YaHei UI", 11F, FontStyle.Bold),
            AutoSize = true,
            ForeColor = Color.FromArgb(30, 32, 38),
        };
        layout.Controls.Add(title, 0, 0);
        layout.SetColumnSpan(title, 3);

        _pl1.Minimum = 2;
        _pl1.Maximum = 38;
        _pl1.DecimalPlaces = 1;
        _pl1.Increment = 0.5m;
        _pl1.Value = 30;
        _pl2.Minimum = 5;
        _pl2.Maximum = 50;
        _pl2.DecimalPlaces = 1;
        _pl2.Increment = 0.5m;
        _pl2.Value = 38;
        _plSeconds.Minimum = 1;
        _plSeconds.Maximum = 16;
        _plSeconds.Value = 8;

        layout.Controls.Add(Field("PL1 (W)", _pl1), 0, 1);
        layout.Controls.Add(Field("PL2 (W)", _pl2), 1, 1);
        layout.Controls.Add(Field("时间窗 (s)", _plSeconds), 2, 1);

        Button read = new() { Text = "读取", Height = LogicalToDeviceUnits(26), Dock = DockStyle.Fill };
        Button write = new() { Text = "应用", Height = LogicalToDeviceUnits(26), Dock = DockStyle.Fill };
        read.Click += (_, _) => ReadPowerLimits();
        write.Click += (_, _) => ApplyPowerLimits();

        FlowLayoutPanel actions = new() { Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight };
        actions.Controls.Add(read);
        actions.Controls.Add(write);
        layout.Controls.Add(actions, 0, 2);
        layout.SetColumnSpan(actions, 3);

        _plCurrent.AutoSize = true;
        _plCurrent.Text = "当前：未读取";
        _plState.AutoSize = true;
        _plState.ForeColor = Color.FromArgb(120, 122, 132);

        FlowLayoutPanel info = new() { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown };
        info.Controls.Add(_plCurrent);
        info.Controls.Add(_plState);
        layout.Controls.Add(info, 0, 3);
        layout.SetColumnSpan(info, 3);

        _powerCard.Padding = new Padding(LogicalToDeviceUnits(14));
        _powerCard.Controls.Add(layout);
        Controls.Add(_powerCard);
    }

    private void BuildLogCard()
    {
        _logList.Dock = DockStyle.Fill;
        _logList.BorderStyle = BorderStyle.None;
        _logList.Font = new Font("Consolas", 8.5F);
        _logList.IntegralHeight = false;

        Label title = new()
        {
            Text = "运行日志",
            Font = new Font("Microsoft YaHei UI", 11F, FontStyle.Bold),
            AutoSize = true,
            Dock = DockStyle.Top,
            Padding = new Padding(0, 0, 0, LogicalToDeviceUnits(6)),
            ForeColor = Color.FromArgb(30, 32, 38),
        };

        _logCard.Padding = new Padding(LogicalToDeviceUnits(14));
        _logCard.Controls.Add(_logList);
        _logCard.Controls.Add(title);
        Controls.Add(_logCard);
    }

    private Control Field(string caption, NumericUpDown input)
    {
        Panel panel = new() { Dock = DockStyle.Fill, Margin = new Padding(0, 0, LogicalToDeviceUnits(8), 0) };
        Label label = new() { Text = caption, AutoSize = true, Dock = DockStyle.Top };
        input.Dock = DockStyle.Top;
        panel.Controls.Add(input);
        panel.Controls.Add(label);
        return panel;
    }

    private void AddLog(string message)
    {
        _logList.Items.Insert(0, $"{DateTime.Now:HH:mm:ss}  {message}");
        while (_logList.Items.Count > 200)
        {
            _logList.Items.RemoveAt(_logList.Items.Count - 1);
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
            AddLog("应用失败：" + error);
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
            AddLog("保存失败：" + saved.Error!.Message);
            return;
        }

        _config = updated;
        bool active = _runtime.ActiveProfile == _editingProfile;
        if (active)
        {
            bool started = _runtime.StartProfile(_editingProfile);
            _applyState.Text = started ? "已应用并热更新" : "已保存，重启控制失败";
            AddLog(started ? "曲线已应用并热更新" : "曲线已保存，控制重启失败：" + _runtime.Status);
        }
        else
        {
            _applyState.Text = "已保存（该方案未启用）";
            AddLog("曲线已保存（方案未启用）");
        }

        RefreshLive();
    }

    private void ReadPowerLimits()
    {
        Result<MsrPowerLimit> created = MsrPowerLimit.Create();
        if (!created.IsOk)
        {
            _plState.Text = created.Error!.Message;
            AddLog("读取 PL 失败：" + created.Error!.Message);
            return;
        }

        using MsrPowerLimit power = created.Value;
        Result<PowerLimitState> state = power.Read();
        if (!state.IsOk)
        {
            _plState.Text = state.Error!.Message;
            AddLog("读取 PL 失败：" + state.Error!.Message);
            return;
        }

        _pl1.Value = (decimal)Math.Clamp(state.Value.Pl1Watts, 2, 38);
        _pl2.Value = (decimal)Math.Clamp(state.Value.Pl2Watts, 5, 50);
        _plSeconds.Value = Math.Clamp((int)Math.Round(state.Value.DurationSeconds), 1, 16);
        _plCurrent.Text = $"当前：PL1 {state.Value.Pl1Watts:0.#} W / PL2 {state.Value.Pl2Watts:0.#} W / {state.Value.DurationSeconds:0.#} s";
        _plState.Text = "读取成功";
        AddLog("已读取 PL 当前值");
    }

    private void ApplyPowerLimits()
    {
        PowerLimit limit = new((double)_pl1.Value, (double)_pl2.Value, (int)_plSeconds.Value);
        if (!PowerLimitRules.TryValidate(limit, out string? error))
        {
            _plState.Text = "参数非法：" + error;
            AddLog("PL 参数非法：" + error);
            return;
        }

        Result<MsrPowerLimit> created = MsrPowerLimit.Create();
        if (!created.IsOk)
        {
            _plState.Text = created.Error!.Message;
            AddLog("写入 PL 失败：" + created.Error!.Message);
            return;
        }

        using MsrPowerLimit power = created.Value;
        Result<Unit> applied = power.Apply(limit);
        if (!applied.IsOk)
        {
            _plState.Text = "写入失败：" + applied.Error!.Message;
            AddLog("写入 PL 失败：" + applied.Error!.Message);
            return;
        }

        Result<PowerLimitState> after = power.Read();
        if (after.IsOk)
        {
            _plCurrent.Text = $"当前：PL1 {after.Value.Pl1Watts:0.#} W / PL2 {after.Value.Pl2Watts:0.#} W / {after.Value.DurationSeconds:0.#} s";
        }

        _plState.Text = "已写入";
        AddLog($"已写入 PL1 {limit.Pl1Watts:0.#} W / PL2 {limit.Pl2Watts:0.#} W / {limit.DurationSeconds} s");
    }
}
