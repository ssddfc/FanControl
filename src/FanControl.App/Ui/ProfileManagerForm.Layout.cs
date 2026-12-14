using FanControl.Abstractions;
using FanControl.App.Ui;
using FanControl.Domain;

namespace FanControl.App;

internal sealed partial class ProfileManagerForm
{
    private void BuildUi()
    {
        TableLayoutPanel root = new()
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 4,
            Padding = new Padding(Logical(14)),
            BackColor = AppTheme.Window,
        };
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, Logical(40)));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, Logical(26)));

        root.Controls.Add(BuildListArea(), 0, 0);
        root.Controls.Add(BuildEditor(), 0, 1);
        root.Controls.Add(BuildActions(), 0, 2);

        _status.AutoSize = false;
        _status.Dock = DockStyle.Fill;
        _status.AutoEllipsis = true;
        _status.ForeColor = AppTheme.TextSecondary;
        root.Controls.Add(_status, 0, 3);

        Controls.Add(root);
    }

    private Control BuildListArea()
    {
        TableLayoutPanel area = new()
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            BackColor = AppTheme.Window,
        };
        area.RowStyles.Add(new RowStyle(SizeType.Absolute, Logical(24)));
        area.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        Label hint = new()
        {
            Text = "每个方案都是一整套配置：风扇（曲线/固定转速）+ 功耗墙 + 电池充电上限。选中后可修改全部内容；「保存」写回该方案，「新建」按当前字段新建一套方案。",
            AutoSize = false,
            Dock = DockStyle.Fill,
            AutoEllipsis = true,
            ForeColor = AppTheme.TextSecondary,
            Font = AppTheme.SmallFont(),
        };
        area.Controls.Add(hint, 0, 0);

        _list.Dock = DockStyle.Fill;
        _list.IntegralHeight = false;
        _list.BorderStyle = BorderStyle.FixedSingle;
        _list.Font = AppTheme.BodyFont();
        _list.BackColor = AppTheme.Surface;
        _list.SelectedIndexChanged += (_, _) =>
        {
            if (!_refreshing)
            {
                UpdateInputs();
            }
        };
        area.Controls.Add(_list, 0, 1);
        return area;
    }

    private Control BuildEditor()
    {
        TableLayoutPanel editor = new()
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 4,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            BackColor = AppTheme.Window,
            Margin = new Padding(0, Logical(8), 0, Logical(8)),
        };
        for (int i = 0; i < 4; i++)
        {
            editor.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        }

        // 名称
        FlowLayoutPanel nameRow = Row();
        nameRow.Controls.Add(Caption("名称"));
        _name.Width = Logical(260);
        _name.Font = AppTheme.BodyFont();
        _name.Margin = new Padding(0, Logical(4), 0, 0);
        nameRow.Controls.Add(_name);

        // 风扇
        FlowLayoutPanel fanRow = Row();
        fanRow.Controls.Add(Caption("风扇"));
        _kind.DropDownStyle = ComboBoxStyle.DropDownList;
        _kind.Items.Add("曲线 (curve)");
        _kind.Items.Add("固定转速 (fixed)");
        _kind.Width = Logical(140);
        _kind.Font = AppTheme.BodyFont();
        _kind.Margin = new Padding(0, Logical(2), Logical(10), 0);
        _kind.SelectedIndexChanged += (_, _) =>
        {
            if (!_refreshing)
            {
                _rpm.Enabled = SelectedKind == ProfileKinds.Fixed;
            }
        };
        fanRow.Controls.Add(_kind);
        fanRow.Controls.Add(Caption("固定转速"));
        _rpm.Minimum = FanLimits.MinControlRpm;
        _rpm.Maximum = FanLimits.MaxFan0Rpm;
        _rpm.Increment = 50;
        _rpm.DecimalPlaces = 0;
        _rpm.Value = 3000;
        _rpm.Width = Logical(100);
        _rpm.Font = AppTheme.BodyFont();
        _rpm.Margin = new Padding(0, Logical(2), 0, 0);
        fanRow.Controls.Add(_rpm);

        // 功耗墙
        FlowLayoutPanel powerRow = Row();
        powerRow.Controls.Add(Caption("功耗墙"));
        ConfigureNumeric(_pl1, (decimal)PowerLimitRules.MinPl1, (decimal)PowerLimitRules.MaxPl1, 0.5m, 1);
        ConfigureNumeric(_pl2, (decimal)PowerLimitRules.MinPl2, (decimal)PowerLimitRules.MaxPl2, 0.5m, 1);
        ConfigureNumeric(_seconds, PowerLimitRules.MinSeconds, PowerLimitRules.MaxSeconds, 1m, 0);
        _seconds.ValueChanged += (_, _) =>
        {
            if (_refreshing)
            {
                return;
            }

            int seconds = (int)_seconds.Value;
            if (PowerLimitRules.IsEncodableSeconds(seconds))
            {
                return;
            }

            _refreshing = true;
            try
            {
                _seconds.Value = PowerLimitRules.NearestEncodableSeconds(seconds);
            }
            finally
            {
                _refreshing = false;
            }
        };
        powerRow.Controls.Add(Caption("PL1"));
        powerRow.Controls.Add(_pl1);
        powerRow.Controls.Add(Caption("PL2"));
        powerRow.Controls.Add(_pl2);
        powerRow.Controls.Add(Caption("时间窗"));
        powerRow.Controls.Add(_seconds);
        powerRow.Controls.Add(BuildToggle(ref _lock, "锁定", () => _lock.Checked = !_lock.Checked));

        // 电池
        FlowLayoutPanel batteryRow = Row();
        batteryRow.Controls.Add(Caption("电池上限"));
        batteryRow.Controls.Add(BuildToggle(
            ref _batteryEnabled,
            "启用",
            () => _batteryEnabled.Checked = !_batteryEnabled.Checked));
        _batteryEnabled.CheckedChanged += (_, _) =>
        {
            if (!_refreshing)
            {
                _batteryLimit.Enabled = _batteryEnabled.Checked && Selected is not null;
            }
        };
        ConfigureNumeric(_batteryLimit, BatteryChargeRules.MinPercent, BatteryChargeRules.MaxPercent, 1m, 0);
        _batteryLimit.Margin = new Padding(0, Logical(2), 0, 0);
        batteryRow.Controls.Add(_batteryLimit);
        batteryRow.Controls.Add(Caption("%"));

        editor.Controls.Add(nameRow, 0, 0);
        editor.Controls.Add(fanRow, 0, 1);
        editor.Controls.Add(powerRow, 0, 2);
        editor.Controls.Add(batteryRow, 0, 3);
        return editor;
    }

    private Control BuildActions()
    {
        FlowLayoutPanel actions = new()
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            BackColor = AppTheme.Window,
        };

        Button add = MakeButton("新建", AddProfile);
        _save = MakeButton("保存", SaveProfile);
        AppTheme.StyleButton(_save, primary: true);
        _setDefault = MakeButton("设为默认", SetDefaultProfile);
        _delete = MakeButton("删除", DeleteProfile);
        Button close = MakeButton("关闭", Close);
        close.Margin = new Padding(Logical(24), 0, 0, 0);

        actions.Controls.Add(add);
        actions.Controls.Add(_save);
        actions.Controls.Add(_setDefault);
        actions.Controls.Add(_delete);
        actions.Controls.Add(close);
        return actions;
    }

    private Button MakeButton(string text, Action onClick)
    {
        Button button = new()
        {
            Text = text,
            Width = Logical(84),
            Height = Logical(30),
            Margin = new Padding(0, 0, Logical(8), 0),
        };
        AppTheme.StyleButton(button);
        button.Click += (_, _) => onClick();
        return button;
    }

    private Label Caption(string text) => new()
    {
        Text = text,
        AutoSize = true,
        ForeColor = AppTheme.TextSecondary,
        Font = AppTheme.SmallFont(),
        Margin = new Padding(0, Logical(6), Logical(6), 0),
    };

    private FlowLayoutPanel Row() => new()
    {
        AutoSize = true,
        AutoSizeMode = AutoSizeMode.GrowAndShrink,
        FlowDirection = FlowDirection.LeftToRight,
        WrapContents = false,
        BackColor = AppTheme.Window,
        Margin = new Padding(0, Logical(2), 0, Logical(2)),
    };

    private Control BuildToggle(ref CheckBox toggle, string label, Action onLabelClick)
    {
        toggle = new ToggleSwitch
        {
            Size = new Size(Logical(42), Logical(22)),
            Margin = new Padding(0, Logical(2), Logical(4), 0),
        };
        FlowLayoutPanel group = Row();
        group.Margin = new Padding(Logical(10), 0, 0, 0);
        group.Controls.Add(toggle);
        Label caption = new()
        {
            Text = label,
            AutoSize = true,
            ForeColor = AppTheme.Text,
            Font = AppTheme.SmallFont(),
            Margin = new Padding(0, Logical(6), 0, 0),
            Cursor = Cursors.Hand,
        };
        caption.Click += (_, _) => onLabelClick();
        group.Controls.Add(caption);
        return group;
    }

    private void ConfigureNumeric(
        NumericUpDown input,
        decimal minimum,
        decimal maximum,
        decimal increment,
        int decimalPlaces)
    {
        input.Minimum = minimum;
        input.Maximum = maximum;
        input.Increment = increment;
        input.DecimalPlaces = decimalPlaces;
        input.Width = Logical(76);
        input.Font = AppTheme.BodyFont();
        input.BorderStyle = BorderStyle.FixedSingle;
        input.BackColor = AppTheme.Surface;
        input.Margin = new Padding(0, Logical(2), Logical(8), 0);
    }

    private int Logical(int value) => LogicalToDeviceUnits(value);
}
