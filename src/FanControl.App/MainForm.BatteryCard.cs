using FanControl.Abstractions;
using FanControl.App.Ui;
using FanControl.Domain;

namespace FanControl.App;

internal sealed partial class MainForm
{
    /// <summary>电池充电上限卡片：启用开关在卡头；改动进入草稿，随右上角「应用」一起写硬件。</summary>
    private void BuildBatteryCard()
    {
        TableLayoutPanel layout = new() { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4 };
        layout.BackColor = AppTheme.Surface;
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, LogicalToDeviceUnits(38)));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, LogicalToDeviceUnits(26)));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        TableLayoutPanel head = new() { Dock = DockStyle.Fill, ColumnCount = 4, RowCount = 1, AutoSize = true };
        head.BackColor = AppTheme.Surface;
        head.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        head.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        head.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        head.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        head.Margin = new Padding(0, 0, 0, LogicalToDeviceUnits(8));

        Label title = CardTitle("电池充电上限");
        _batteryEnabled.Size = new Size(LogicalToDeviceUnits(42), LogicalToDeviceUnits(22));
        _batteryEnabled.Anchor = AnchorStyles.Right;
        _batteryEnabled.Margin = new Padding(LogicalToDeviceUnits(8), 0, 0, 0);
        _batteryEnabled.CheckedChanged += (_, _) =>
        {
            if (_syncingBattery)
            {
                return;
            }

            _batterySlider.Enabled = _batteryEnabled.Checked && !_applying && !_powerBusy;
            MarkDirty();
        };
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
        enableLabel.Click += (_, _) => _batteryEnabled.Checked = !_batteryEnabled.Checked;
        head.Controls.Add(title, 0, 0);
        head.Controls.Add(enableLabel, 2, 0);
        head.Controls.Add(_batteryEnabled, 3, 0);

        TableLayoutPanel row = new() { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 1 };
        row.BackColor = AppTheme.Surface;
        row.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        row.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        row.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        Label caption = FieldLabel("上限");
        caption.Anchor = AnchorStyles.Left;
        caption.Margin = new Padding(0, 0, LogicalToDeviceUnits(8), 0);

        _batterySlider.Minimum = BatteryChargeRules.MinPercent;
        _batterySlider.Maximum = BatteryChargeRules.MaxPercent;
        _batterySlider.Dock = DockStyle.Fill;
        _batterySlider.Margin = new Padding(0, 0, LogicalToDeviceUnits(6), 0);
        _batterySlider.ValueChanged += (_, _) =>
        {
            _batteryPercent.Text = $"{_batterySlider.Value}%";
            if (!_syncingBattery)
            {
                MarkDirty();
            }
        };

        _batteryPercent.AutoSize = false;
        _batteryPercent.Width = LogicalToDeviceUnits(46);
        _batteryPercent.Height = LogicalToDeviceUnits(28);
        _batteryPercent.TextAlign = ContentAlignment.MiddleCenter;
        _batteryPercent.Font = AppTheme.BodyFont();
        _batteryPercent.ForeColor = AppTheme.Text;
        _batteryPercent.Anchor = AnchorStyles.Left;
        _batteryPercent.Margin = Padding.Empty;

        row.Controls.Add(caption, 0, 0);
        row.Controls.Add(_batterySlider, 1, 0);
        row.Controls.Add(_batteryPercent, 2, 0);

        Label hint = new()
        {
            Text = "到达上限后停止充电 · 100% = 不限制",
            AutoSize = false,
            Dock = DockStyle.Fill,
            AutoEllipsis = true,
            ForeColor = AppTheme.TextSecondary,
            Font = AppTheme.SmallFont(),
            TextAlign = ContentAlignment.MiddleLeft,
            Margin = new Padding(0, LogicalToDeviceUnits(8), 0, 0),
        };

        layout.Controls.Add(head, 0, 0);
        layout.Controls.Add(row, 0, 1);
        layout.Controls.Add(hint, 0, 2);

        _batteryCard.SetPadding(18);
        _batteryCard.Controls.Add(layout);

        LoadBatteryFieldsFromConfig();
    }

    private void LoadBatteryFieldsFromConfig()
    {
        _syncingBattery = true;
        try
        {
            BatteryChargeSettingsConfig battery = EditingBattery;
            _batteryEnabled.Checked = battery.Enabled;
            _batterySlider.Value = Math.Clamp(
                battery.LimitPercent, BatteryChargeRules.MinPercent, BatteryChargeRules.MaxPercent);
            _batteryPercent.Text = $"{_batterySlider.Value}%";
            _batterySlider.Enabled = battery.Enabled;
        }
        finally
        {
            _syncingBattery = false;
        }
    }
}
