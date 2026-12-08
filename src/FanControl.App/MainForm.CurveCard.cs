using FanControl.Abstractions;
using FanControl.Domain;

namespace FanControl.App;

internal sealed partial class MainForm
{
    private void BuildCurveCard()
    {
        TableLayoutPanel layout = new() { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2 };
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, LogicalToDeviceUnits(52)));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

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
                MarkDirty();
            }
        };
        BuildFixedPanel();
        host.Controls.Add(_fixedPanel);
        host.Controls.Add(_editor);

        layout.Controls.Add(head, 0, 0);
        layout.Controls.Add(host, 0, 1);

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
                MarkDirty();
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
    }
}
