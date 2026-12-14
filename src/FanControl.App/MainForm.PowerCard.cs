using FanControl.Abstractions;
using FanControl.App.Ui;
using FanControl.Domain;

namespace FanControl.App;

internal sealed partial class MainForm
{
    private void BuildPowerCard()
    {
        TableLayoutPanel layout = new() { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 4 };
        layout.BackColor = AppTheme.Surface;
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 34));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, LogicalToDeviceUnits(30)));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, LogicalToDeviceUnits(20)));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, LogicalToDeviceUnits(34)));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        Label title = CardTitle("功耗墙 PL");
        title.Margin = new Padding(0, 0, 0, LogicalToDeviceUnits(6));
        layout.Controls.Add(title, 0, 0);
        layout.SetColumnSpan(title, 3);

        ConfigurePowerInput(_pl1, (int)PowerLimitRules.MinPl1, (int)PowerLimitRules.MaxPl1, 30, 0.5m, 1);
        ConfigurePowerInput(_pl2, (int)PowerLimitRules.MinPl2, (int)PowerLimitRules.MaxPl2, 38, 0.5m, 1);
        ConfigurePowerInput(_plSeconds, PowerLimitRules.MinSeconds, PowerLimitRules.MaxSeconds, 8, 1m, 0);

        layout.Controls.Add(FieldLabel("PL1 (W)"), 0, 1);
        layout.Controls.Add(FieldLabel("PL2 (W)"), 1, 1);
        layout.Controls.Add(FieldLabel("时间窗 (s)"), 2, 1);
        layout.Controls.Add(_pl1, 0, 2);
        layout.Controls.Add(_pl2, 1, 2);
        layout.Controls.Add(_plSeconds, 2, 2);

        // 锁定开关紧跟在它控制的 PL 参数下面
        _plLock.Size = new Size(LogicalToDeviceUnits(42), LogicalToDeviceUnits(22));
        _plLock.Anchor = AnchorStyles.Left;
        _plLock.Margin = new Padding(LogicalToDeviceUnits(2), LogicalToDeviceUnits(4), LogicalToDeviceUnits(8), 0);
        Label lockLabel = new()
        {
            Text = "锁定并监视漂移（每 10 s）",
            AutoSize = true,
            Font = AppTheme.BodyFont(),
            ForeColor = AppTheme.Text,
            Anchor = AnchorStyles.Left,
            Margin = new Padding(0, LogicalToDeviceUnits(4), 0, 0),
            Cursor = Cursors.Hand,
        };
        lockLabel.Click += (_, _) => _plLock.Checked = !_plLock.Checked;
        FlowLayoutPanel lockRow = new()
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            AutoSize = true,
            Margin = new Padding(0, LogicalToDeviceUnits(12), 0, 0),
        };
        lockRow.Controls.Add(_plLock);
        lockRow.Controls.Add(lockLabel);
        layout.Controls.Add(lockRow, 0, 3);
        layout.SetColumnSpan(lockRow, 3);

        _powerCard.SetPadding(18);
        _powerCard.Controls.Add(layout);

        PowerLimitSettingsConfig initial = EditingPower;
        _pl1.Value = (decimal)Math.Clamp(initial.Pl1Watts, PowerLimitRules.MinPl1, PowerLimitRules.MaxPl1);
        _pl2.Value = (decimal)Math.Clamp(initial.Pl2Watts, PowerLimitRules.MinPl2, PowerLimitRules.MaxPl2);
        _plSeconds.Value = Math.Clamp(
            initial.DurationSeconds, PowerLimitRules.MinSeconds, PowerLimitRules.MaxSeconds);
        _plLock.Checked = initial.Locked;

        // 值变化只影响草稿；真正写硬件/落盘统一走顶部「应用全部」。
        _pl1.ValueChanged += (_, _) => MarkDirtyUnlessSyncing();
        _pl2.ValueChanged += (_, _) => MarkDirtyUnlessSyncing();
        _plSeconds.ValueChanged += (_, _) =>
        {
            int seconds = (int)_plSeconds.Value;
            if (!PowerLimitRules.IsEncodableSeconds(seconds))
            {
                // 硬件只能编码 1/2/4/8/16 s；输入其它值时自动取最近值，避免“写了 12 却回读 8”。
                _plSeconds.Value = PowerLimitRules.NearestEncodableSeconds(seconds);
                return;
            }

            MarkDirtyUnlessSyncing();
        };
        _plLock.CheckedChanged += (_, _) => MarkDirtyUnlessSyncing();
    }

    private void ConfigurePowerInput(
        NumericUpDown input,
        int minimum,
        int maximum,
        int value,
        decimal increment,
        int decimalPlaces)
    {
        input.Minimum = minimum;
        input.Maximum = maximum;
        input.Value = value;
        input.Increment = increment;
        input.DecimalPlaces = decimalPlaces;
        input.BorderStyle = BorderStyle.FixedSingle;
        input.BackColor = AppTheme.Surface;
        input.Font = AppTheme.BodyFont();
        input.Width = LogicalToDeviceUnits(96);
        input.Anchor = AnchorStyles.Left;
        input.Margin = new Padding(LogicalToDeviceUnits(3), 0, 0, 0);
    }

    private Label FieldLabel(string text) => new()
    {
        Text = text,
        AutoSize = true,
        ForeColor = AppTheme.TextSecondary,
        Font = AppTheme.SmallFont(),
        Margin = new Padding(LogicalToDeviceUnits(3), LogicalToDeviceUnits(2), 0, 0),
    };

    private void MarkDirtyUnlessSyncing()
    {
        if (!_syncingPower)
        {
            MarkDirty();
        }
    }

    /// <summary>把「读取全部」或「应用全部」后的 PL 回读值同步到输入框。</summary>
    private void RefreshReadValues(bool fromApply)
    {
        if (_lastReadPower is not { } state)
        {
            return;
        }

        _syncingPower = true;
        try
        {
            _pl1.Value = (decimal)Math.Clamp(state.Pl1Watts, (double)_pl1.Minimum, (double)_pl1.Maximum);
            _pl2.Value = (decimal)Math.Clamp(state.Pl2Watts, (double)_pl2.Minimum, (double)_pl2.Maximum);
            _plSeconds.Value = Math.Clamp(
                (int)Math.Round(state.DurationSeconds),
                (int)_plSeconds.Minimum,
                (int)_plSeconds.Maximum);
        }
        finally
        {
            _syncingPower = false;
        }

        if (!fromApply)
        {
            MarkDirty();
        }
    }
}
