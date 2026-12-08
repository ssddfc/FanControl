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
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, LogicalToDeviceUnits(30)));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, LogicalToDeviceUnits(30)));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, LogicalToDeviceUnits(24)));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        Label title = CardTitle("PL 功耗墙");
        layout.Controls.Add(title, 0, 0);
        layout.SetColumnSpan(title, 3);

        // 数值框不用 Dock=Fill：列宽变窄时 NumericUpDown 不会缩到首选宽度以下，
        // 会溢出到下一列（宽屏左栏 36% 实测重叠）。固定宽度 + 左对齐最稳。
        ConfigurePowerInput(_pl1, 2, 38, 30, 0.5m, 1);
        ConfigurePowerInput(_pl2, 5, 50, 38, 0.5m, 1);
        ConfigurePowerInput(_plSeconds, 1, 16, 8, 1m, 0);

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

        _plApply.Text = "应用";
        _plApply.Width = LogicalToDeviceUnits(64);
        _plApply.Height = LogicalToDeviceUnits(26);
        _plApply.Click += (_, _) => ApplyPowerLimits();

        _plLock.Text = "锁定并监视漂移（每 10 s）";
        _plLock.AutoSize = true;
        _plLock.Anchor = AnchorStyles.Left;
        _plLock.Margin = new Padding(LogicalToDeviceUnits(3), 0, 0, 0);

        FlowLayoutPanel actions = new()
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
        };
        actions.Controls.Add(_plRead);
        actions.Controls.Add(_plApply);
        layout.Controls.Add(actions, 0, 3);
        layout.SetColumnSpan(actions, 3);
        layout.Controls.Add(_plLock, 0, 4);
        layout.SetColumnSpan(_plLock, 3);

        _plCurrent.AutoSize = true;
        _plCurrent.Text = "当前：未读取";
        _plState.AutoSize = true;
        _plState.Visible = false;
        _plState.ForeColor = Color.FromArgb(120, 122, 132);
        _plWatchdog.AutoSize = false;
        _plWatchdog.Dock = DockStyle.Top;
        _plWatchdog.Height = LogicalToDeviceUnits(20);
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

        _pl1.Value = (decimal)Math.Clamp(_config.PowerLimit.Pl1Watts, 2, 38);
        _pl2.Value = (decimal)Math.Clamp(_config.PowerLimit.Pl2Watts, 5, 50);
        _plSeconds.Value = Math.Clamp(_config.PowerLimit.DurationSeconds, 1, 16);
        _plLock.Checked = _config.PowerLimit.Locked;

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
        RefreshReadValues);

    private void ApplyPowerLimits()
    {
        PowerLimit limit = new((double)_pl1.Value, (double)_pl2.Value, (int)_plSeconds.Value);
        if (!PowerLimitRules.TryValidate(limit, out string? error))
        {
            _plState.Text = "参数非法：" + error;
            AddLog("PL 参数非法：" + error);
            return;
        }

        bool locked = _plLock.Checked;
        AppConfig updated = _config with
        {
            PowerLimit = new PowerLimitSettingsConfig
            {
                Pl1Watts = limit.Pl1Watts,
                Pl2Watts = limit.Pl2Watts,
                DurationSeconds = limit.DurationSeconds,
                Locked = locked,
            },
        };

        // 配置写盘与 ConfigChanged 事件留在 UI 线程，避免托盘菜单被后台线程改动。
        Result<Unit> saved = PersistConfig(updated);
        if (!saved.IsOk)
        {
            _plState.Text = "保存 PL 设置失败：" + saved.Error!.Message;
            AddLog("保存 PL 设置失败：" + saved.Error!.Message);
            return;
        }

        RunPower(
            locked ? "写入并锁定 PL" : "写入 PL",
            () => ApplyPowerCore(limit, locked),
            RefreshReadValues);
    }

    private string ApplyPowerCore(PowerLimit limit, bool locked)
    {
        if (locked)
        {
            Result<Unit> result = _runtime.EnablePowerLimitLock(limit);
            if (!result.IsOk)
            {
                return "锁定失败：" + result.Error!.Message;
            }

            PowerLimitWatchdogStatus status = _runtime.PowerLimitStatus;
            if (status.Pl1Watts is { } pl1 && status.Pl2Watts is { } pl2)
            {
                _lastReadPower = new PowerLimitState(
                    pl1,
                    pl2,
                    status.DurationSeconds ?? limit.DurationSeconds);
            }

            return $"已写入并锁定 PL1 {limit.Pl1Watts:0.#} W / PL2 {limit.Pl2Watts:0.#} W / " +
                   $"{limit.DurationSeconds} s，看门狗每 10 s 检查";
        }

        _runtime.DisablePowerLimitLock();

        Result<MsrPowerLimit> created2 = MsrPowerLimit.Create();
        if (!created2.IsOk)
        {
            return "PL 设置已保存，但写入失败：" + created2.Error!.Message;
        }

        using MsrPowerLimit power2 = created2.Value;
        Result<Unit> applied = power2.Apply(limit);
        if (!applied.IsOk)
        {
            return "写入 PL 失败：" + applied.Error!.Message;
        }

        Result<PowerLimitState> state = power2.Read();
        if (!state.IsOk)
        {
            return "写入成功，但回读失败：" + state.Error!.Message;
        }

        _lastReadPower = state.Value;
        return $"已写入并保存 PL1 {state.Value.Pl1Watts:0.#} W / PL2 {state.Value.Pl2Watts:0.#} W / " +
               $"{state.Value.DurationSeconds:0.#} s（未锁定）";
    }

    private void RefreshReadValues()
    {
        if (_lastReadPower is not { } state)
        {
            return;
        }

        _pl1.Value = (decimal)Math.Clamp(state.Pl1Watts, (double)_pl1.Minimum, (double)_pl1.Maximum);
        _pl2.Value = (decimal)Math.Clamp(state.Pl2Watts, (double)_pl2.Minimum, (double)_pl2.Maximum);
        _plSeconds.Value = Math.Clamp(
            (int)Math.Round(state.DurationSeconds),
            (int)_plSeconds.Minimum,
            (int)_plSeconds.Maximum);
        _plCurrent.Text = $"当前：PL1 {state.Pl1Watts:0.#} W / PL2 {state.Pl2Watts:0.#} W / {state.DurationSeconds:0.#} s";
    }
}
