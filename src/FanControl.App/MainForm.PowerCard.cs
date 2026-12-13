using FanControl.Abstractions;
using FanControl.Domain;
using FanControl.Drivers;
using FanControl.Engine;

namespace FanControl.App;

internal sealed partial class MainForm
{
    private void BuildPowerCard()
    {
        TableLayoutPanel layout = new() { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 6 };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 34));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, LogicalToDeviceUnits(26)));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, LogicalToDeviceUnits(20)));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, LogicalToDeviceUnits(34)));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, LogicalToDeviceUnits(32)));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, LogicalToDeviceUnits(28)));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        Label title = CardTitle("PL 功耗墙");
        layout.Controls.Add(title, 0, 0);
        layout.SetColumnSpan(title, 3);

        // 数值框不用 Dock=Fill：列宽变窄时 NumericUpDown 不会缩到首选宽度以下，
        // 会溢出到下一列（宽屏左栏 36% 实测重叠）。固定宽度 + 左对齐最稳。
        // 上下限只来自 PowerLimitRules，UI 不再自己写字面量：PL1 最高 38 W 只有一处定义。
        ConfigurePowerInput(_pl1, (int)PowerLimitRules.MinPl1, (int)PowerLimitRules.MaxPl1, 30, 0.5m, 1);
        ConfigurePowerInput(_pl2, (int)PowerLimitRules.MinPl2, (int)PowerLimitRules.MaxPl2, 38, 0.5m, 1);
        ConfigurePowerInput(_plSeconds, PowerLimitRules.MinSeconds, PowerLimitRules.MaxSeconds, 8, 1m, 0);

        layout.Controls.Add(FieldLabel("PL1 (W)"), 0, 1);
        layout.Controls.Add(FieldLabel("PL2 (W)"), 1, 1);
        layout.Controls.Add(FieldLabel("时间窗 (s)"), 2, 1);
        layout.Controls.Add(_pl1, 0, 2);
        layout.Controls.Add(_pl2, 1, 2);
        layout.Controls.Add(_plSeconds, 2, 2);

        _plRead.Text = "读取";
        _plRead.Width = LogicalToDeviceUnits(64);
        _plRead.Height = LogicalToDeviceUnits(26);
        _plRead.Click += (_, _) => ReadPowerLimits();

        _plLock.Text = "锁定并监视漂移（每 10 s）";
        _plLock.AutoSize = true;
        _plLock.Anchor = AnchorStyles.Left;
        _plLock.Margin = new Padding(LogicalToDeviceUnits(3), 0, 0, 0);

        FlowLayoutPanel actions = new()
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            Margin = Padding.Empty,
        };
        actions.Controls.Add(_plRead);
        Label applyHint = new()
        {
            Text = "仅 1/2/4/8/16 s",
            AutoSize = true,
            ForeColor = Color.FromArgb(120, 122, 132),
            Font = new Font("Microsoft YaHei UI", 8.25F),
            Margin = new Padding(LogicalToDeviceUnits(10), LogicalToDeviceUnits(7), 0, 0),
        };
        actions.Controls.Add(applyHint);
        layout.Controls.Add(actions, 0, 3);
        layout.SetColumnSpan(actions, 3);
        layout.Controls.Add(_plLock, 0, 4);
        layout.SetColumnSpan(_plLock, 3);

        _plCurrent.AutoSize = true;
        _plCurrent.Text = "当前：未读取";
        _plState.AutoSize = false;
        _plState.Dock = DockStyle.Top;
        _plState.Height = LogicalToDeviceUnits(20);
        _plState.AutoEllipsis = true;
        _plState.Visible = false;
        _plState.ForeColor = Color.FromArgb(120, 122, 132);
        _plWatchdog.AutoSize = false;
        _plWatchdog.Dock = DockStyle.Top;
        _plWatchdog.Height = LogicalToDeviceUnits(34);
        _plWatchdog.AutoEllipsis = true;
        _plWatchdog.ForeColor = Color.FromArgb(120, 122, 132);
        _plWatchdog.Font = new Font("Microsoft YaHei UI", 8.25F);
        _plWatchdog.Text = "看门狗：未锁定";

        TableLayoutPanel info = new() { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3 };
        info.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        info.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        info.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        info.Controls.Add(_plCurrent, 0, 0);
        info.Controls.Add(_plState, 0, 1);
        info.Controls.Add(_plWatchdog, 0, 2);
        layout.Controls.Add(info, 0, 5);
        layout.SetColumnSpan(info, 3);

        _pl1.Value = (decimal)Math.Clamp(_config.PowerLimit.Pl1Watts, PowerLimitRules.MinPl1, PowerLimitRules.MaxPl1);
        _pl2.Value = (decimal)Math.Clamp(_config.PowerLimit.Pl2Watts, PowerLimitRules.MinPl2, PowerLimitRules.MaxPl2);
        _plSeconds.Value = Math.Clamp(
            _config.PowerLimit.DurationSeconds, PowerLimitRules.MinSeconds, PowerLimitRules.MaxSeconds);
        _plLock.Checked = _config.PowerLimit.Locked;

        // 值变化只影响草稿；真正写硬件/落盘统一走顶部「应用」。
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

        _powerCard.Padding = new Padding(LogicalToDeviceUnits(14));
        _powerCard.Controls.Add(layout);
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
        input.Width = LogicalToDeviceUnits(96);
        input.Anchor = AnchorStyles.Left;
        input.Margin = new Padding(LogicalToDeviceUnits(3), 0, 0, 0);
    }

    private Label FieldLabel(string text) => new()
    {
        Text = text,
        AutoSize = true,
        ForeColor = Color.FromArgb(110, 112, 122),
        Font = new Font("Microsoft YaHei UI", 8.25F),
        Margin = new Padding(LogicalToDeviceUnits(3), LogicalToDeviceUnits(2), 0, 0),
    };

    private void MarkDirtyUnlessSyncing()
    {
        if (!_syncingPower)
        {
            MarkDirty();
        }
    }

    private void ReadPowerLimits() => RunPower(
        "读取 PL",
        () =>
        {
            Result<MsrPowerLimit> created = MsrPowerLimit.Create();
            if (!created.IsOk)
            {
                return "读取 PL 失败：" + created.Error!.Message;
            }

            using MsrPowerLimit power = created.Value;
            Result<PowerLimitState> state = power.Read();
            if (!state.IsOk)
            {
                return "读取 PL 失败：" + state.Error!.Message;
            }

            _lastReadPower = state.Value;
            return $"当前 PL1 {state.Value.Pl1Watts:0.#} W / PL2 {state.Value.Pl2Watts:0.#} W / " +
                   $"{state.Value.DurationSeconds:0.#} s";
        },
        () => RefreshReadValues(fromApply: false));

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

        _plCurrent.Text = $"当前：PL1 {state.Pl1Watts:0.#} W / PL2 {state.Pl2Watts:0.#} W / {state.DurationSeconds:0.#} s";

        if (!fromApply)
        {
            MarkDirty();
        }
    }
}
