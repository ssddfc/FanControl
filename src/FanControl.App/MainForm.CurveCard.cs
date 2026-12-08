using FanControl.Abstractions;
using FanControl.Domain;

namespace FanControl.App;

internal sealed partial class MainForm
{
    private void BuildCurveCard()
    {
        TableLayoutPanel layout = new() { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3 };
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, LogicalToDeviceUnits(52)));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, LogicalToDeviceUnits(40)));

        TableLayoutPanel head = new() { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2 };
        head.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        head.RowStyles.Add(new RowStyle(SizeType.Absolute, LogicalToDeviceUnits(20)));
        StyleCardTitle(_curveTitle, "风扇曲线");
        head.Controls.Add(_curveTitle, 0, 0);
        _curveHint.Text = string.Empty;
        _curveHint.AutoSize = false;
        _curveHint.Dock = DockStyle.Fill;
        _curveHint.AutoEllipsis = true;
        _curveHint.Font = new Font("Microsoft YaHei UI", 8.25F);
        _curveHint.ForeColor = Color.FromArgb(120, 122, 132);
        _curveHint.Margin = Padding.Empty;
        head.Controls.Add(_curveHint, 0, 1);

        Panel host = new() { Dock = DockStyle.Fill };
        _editor.Dock = DockStyle.Fill;
        _editor.PointsChanged += (_, _) =>
        {
            if (!_syncingProfile)
            {
                _applyState.Text = "有未应用的修改";
            }
        };
        BuildFixedPanel();
        host.Controls.Add(_fixedPanel);
        host.Controls.Add(_editor);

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
        apply.Click += (_, _) => ApplyEditedProfile();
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
        layout.Controls.Add(host, 0, 1);
        layout.Controls.Add(footer, 0, 2);

        _curveCard.Padding = new Padding(LogicalToDeviceUnits(14));
        _curveCard.Controls.Add(layout);
    }

    private void BuildFixedPanel()
    {
        _fixedPanel.Dock = DockStyle.Fill;
        _fixedPanel.Visible = false;
        _fixedPanel.Padding = new Padding(LogicalToDeviceUnits(6), LogicalToDeviceUnits(10), LogicalToDeviceUnits(6), 0);

        TableLayoutPanel rows = new() { Dock = DockStyle.Top, ColumnCount = 1, RowCount = 3, AutoSize = true };
        rows.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        rows.RowStyles.Add(new RowStyle(SizeType.Absolute, LogicalToDeviceUnits(30)));
        rows.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        Label caption = new()
        {
            Text = $"固定转速（RPM，{FanLimits.MinControlRpm}–{FanLimits.MaxFan0Rpm}）",
            AutoSize = true,
            ForeColor = Color.FromArgb(110, 112, 122),
            Font = new Font("Microsoft YaHei UI", 8.25F),
        };

        _fixedRpm.Minimum = FanLimits.MinControlRpm;
        _fixedRpm.Maximum = FanLimits.MaxFan0Rpm;
        _fixedRpm.Increment = 50;
        _fixedRpm.DecimalPlaces = 0;
        _fixedRpm.Value = 3000;
        _fixedRpm.Width = LogicalToDeviceUnits(120);
        _fixedRpm.Location = new Point(0, LogicalToDeviceUnits(2));
        _fixedRpm.ValueChanged += (_, _) =>
        {
            if (!_syncingProfile)
            {
                _applyState.Text = "有未应用的修改";
            }
        };

        Label hint = new()
        {
            Text = "固定方案忽略温度，但仍受限幅、800 RPM/s 限速与安全模式约束。",
            AutoSize = true,
            ForeColor = Color.FromArgb(120, 122, 132),
            Font = new Font("Microsoft YaHei UI", 8.25F),
            Margin = new Padding(0, LogicalToDeviceUnits(4), 0, 0),
        };

        rows.Controls.Add(caption, 0, 0);
        rows.Controls.Add(_fixedRpm, 0, 1);
        rows.Controls.Add(hint, 0, 2);
        _fixedPanel.Controls.Add(rows);
    }

    private void LoadProfileIntoEditor(string profileId)
    {
        FanProfileConfig? profile = _config.Profiles.FirstOrDefault(p => p.Id == profileId);
        if (profile is null)
        {
            return;
        }

        bool fixedKind = profile.Kind == ProfileKinds.Fixed;
        _syncingProfile = true;
        try
        {
            _editor.Visible = !fixedKind;
            _fixedPanel.Visible = fixedKind;
            if (fixedKind)
            {
                _fixedRpm.Value = Math.Clamp(
                    profile.FixedRpm ?? FanLimits.MinControlRpm,
                    FanLimits.MinControlRpm,
                    FanLimits.MaxFan0Rpm);
            }
            else
            {
                _editor.SetPoints(profile.Curve);
            }
        }
        finally
        {
            _syncingProfile = false;
        }

        _curveTitle.Text = fixedKind ? "固定转速" : "风扇曲线";
        _curveHint.Text = fixedKind
            ? "固定转速方案：不随温度变化，仍受限幅与安全策略保护"
            : "点击添加 · 拖动调整 · 右键删除 · 悬停看坐标 · 虚线 = 90°C 温度墙";
        _applyState.Text = string.Empty;
    }

    private void ApplyEditedProfile()
    {
        FanProfileConfig? profile = _config.Profiles.FirstOrDefault(p => p.Id == _editingProfile);
        if (profile is null)
        {
            _applyState.Text = "找不到方案";
            return;
        }

        Result<AppConfig> edited = profile.Kind == ProfileKinds.Fixed
            ? ProfileEditor.SetFixedRpm(_config, profile.Id, (int)_fixedRpm.Value)
            : ProfileEditor.SetCurve(_config, profile.Id, _editor.GetPoints().ToList());

        if (!edited.IsOk)
        {
            _applyState.Text = "应用失败：" + edited.Error!.Message;
            AddLog("应用失败：" + edited.Error!.Message);
            return;
        }

        Result<Unit> saved = PersistConfig(edited.Value);
        if (!saved.IsOk)
        {
            _applyState.Text = "保存失败：" + saved.Error!.Message;
            AddLog("保存失败：" + saved.Error!.Message);
            return;
        }

        _config = edited.Value;
        bool active = _runtime.ActiveProfile == _editingProfile;
        if (active)
        {
            bool started = _runtime.StartProfile(_editingProfile);
            _applyState.Text = started ? "已应用并热更新" : "已保存，重启控制失败";
            AddLog(started ? "方案已应用并热更新" : "方案已保存，控制重启失败：" + _runtime.Status);
        }
        else
        {
            _applyState.Text = "已保存（该方案未启用）";
            AddLog("方案已保存（该方案未启用）");
        }

        RefreshLive();
    }
}
