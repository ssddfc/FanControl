using FanControl.Abstractions;
using FanControl.App.Ui;
using FanControl.Domain;

namespace FanControl.App;

internal sealed partial class MainForm
{
    private void BuildCurveCard()
    {
        TableLayoutPanel layout = new() { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4 };
        layout.BackColor = AppTheme.Surface;
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, LogicalToDeviceUnits(22)));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        // 卡头：标题 + 该功能的启用开关（功能开关紧跟它控制的功能）
        TableLayoutPanel head = new() { Dock = DockStyle.Fill, ColumnCount = 4, RowCount = 1, AutoSize = true };
        head.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        head.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        head.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        head.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        head.Margin = new Padding(0, 0, 0, LogicalToDeviceUnits(10));
        StyleCardTitle(_curveTitle, "风扇控制");
        _enableCheck.Size = new Size(LogicalToDeviceUnits(42), LogicalToDeviceUnits(22));
        _enableCheck.Anchor = AnchorStyles.Right;
        _enableCheck.Margin = new Padding(LogicalToDeviceUnits(8), 0, 0, 0);
        _enableCheck.CheckedChanged += (_, _) => ToggleEnableView(_enableCheck.Checked);
        Label enableLabel = new()
        {
            Text = "启用",
            AutoSize = true,
            Font = AppTheme.BodyFont(),
            ForeColor = AppTheme.Text,
            Anchor = AnchorStyles.Right,
            Margin = Padding.Empty,
            Cursor = Cursors.Hand,
        };
        enableLabel.Click += (_, _) => _enableCheck.Checked = !_enableCheck.Checked;
        head.Controls.Add(_curveTitle, 0, 0);
        head.Controls.Add(enableLabel, 2, 0);
        head.Controls.Add(_enableCheck, 3, 0);

        // 方案选择
        TableLayoutPanel profileRow = new()
        {
            Dock = DockStyle.Fill,
            ColumnCount = 4,
            RowCount = 1,
            AutoSize = false,
            Height = LogicalToDeviceUnits(30),
        };
        profileRow.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        profileRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        profileRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        profileRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        profileRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        profileRow.Margin = new Padding(0, 0, 0, LogicalToDeviceUnits(8));

        Label profileCaption = FieldLabel("方案");
        profileCaption.Anchor = AnchorStyles.Left;
        profileCaption.Margin = new Padding(0, 0, LogicalToDeviceUnits(8), 0);

        _profiles.DropDownStyle = ComboBoxStyle.DropDownList;
        _profiles.Font = AppTheme.BodyFont();
        _profiles.BackColor = AppTheme.Surface;
        _profiles.Width = LogicalToDeviceUnits(220);
        _profiles.Anchor = AnchorStyles.Left;
        _profiles.Margin = Padding.Empty;
        _profiles.SelectedIndexChanged += (_, _) => OnProfileSelected();

        _manageButton.Text = "管理…";
        _manageButton.Width = LogicalToDeviceUnits(68);
        _manageButton.Height = LogicalToDeviceUnits(28);
        _manageButton.Anchor = AnchorStyles.Right;
        _manageButton.Margin = new Padding(LogicalToDeviceUnits(8), 0, 0, 0);
        _manageButton.Click += (_, _) => OpenProfileManager();

        profileRow.Controls.Add(profileCaption, 0, 0);
        profileRow.Controls.Add(_profiles, 1, 0);
        profileRow.Controls.Add(_manageButton, 2, 0);

        _curveHint.Text = string.Empty;
        _curveHint.AutoSize = false;
        _curveHint.Dock = DockStyle.Fill;
        _curveHint.AutoEllipsis = true;
        _curveHint.Font = AppTheme.SmallFont();
        _curveHint.ForeColor = AppTheme.TextSecondary;
        _curveHint.Margin = Padding.Empty;
        _curveHint.TextAlign = ContentAlignment.MiddleLeft;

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
        layout.Controls.Add(profileRow, 0, 1);
        layout.Controls.Add(_curveHint, 0, 2);
        layout.Controls.Add(host, 0, 3);

        _curveCard.SetPadding(18);
        _curveCard.Controls.Add(layout);

        RefreshProfileCombo();
    }

    private void BuildFixedPanel()
    {
        _fixedPanel.BackColor = AppTheme.Surface;
        _fixedPanel.Dock = DockStyle.Fill;
        _fixedPanel.Visible = false;
        _fixedPanel.Padding = new Padding(LogicalToDeviceUnits(6), LogicalToDeviceUnits(10), LogicalToDeviceUnits(6), 0);

        TableLayoutPanel rows = new() { Dock = DockStyle.Top, ColumnCount = 1, RowCount = 3, AutoSize = true };
        rows.BackColor = AppTheme.Surface;
        rows.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        rows.RowStyles.Add(new RowStyle(SizeType.Absolute, LogicalToDeviceUnits(30)));
        rows.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        Label caption = new()
        {
            Text = $"固定转速（RPM，{FanLimits.MinControlRpm}–{FanLimits.MaxFan0Rpm}）",
            AutoSize = true,
            ForeColor = AppTheme.TextSecondary,
            Font = AppTheme.SmallFont(),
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
            ForeColor = AppTheme.TextSecondary,
            Font = AppTheme.SmallFont(),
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

        _curveHint.Text = fixedKind
            ? "固定转速方案：不随温度变化，仍受限幅与安全策略保护"
            : "点击添加 · 拖动调整 · 右键删除 · 悬停看坐标 · 虚线 = 90°C 温度墙";
    }
}
