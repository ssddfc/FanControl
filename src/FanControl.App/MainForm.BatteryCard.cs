using FanControl.Abstractions;
using FanControl.Domain;

namespace FanControl.App;

internal sealed partial class MainForm
{
    /// <summary>电池充电上限卡片：启用开关 + 80–100% 数值 + 应用；状态来自 EC 回读。</summary>
    private void BuildBatteryCard()
    {
        TableLayoutPanel layout = new() { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 3 };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, LogicalToDeviceUnits(26)));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, LogicalToDeviceUnits(32)));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        Label title = CardTitle("电池充电上限");
        layout.Controls.Add(title, 0, 0);
        layout.SetColumnSpan(title, 2);

        _batteryEnabled.Text = "启用上限";
        _batteryEnabled.AutoSize = true;
        _batteryEnabled.Anchor = AnchorStyles.Left;
        _batteryEnabled.CheckedChanged += (_, _) =>
        {
            if (!_syncingBattery)
            {
                _batteryPercent.Enabled = _batteryEnabled.Checked && !_applying && !_powerBusy;
            }
        };

        _batteryPercent.Minimum = BatteryChargeRules.MinPercent;
        _batteryPercent.Maximum = BatteryChargeRules.MaxPercent;
        _batteryPercent.Increment = 1m;
        _batteryPercent.DecimalPlaces = 0;
        _batteryPercent.Width = LogicalToDeviceUnits(64);
        _batteryPercent.Anchor = AnchorStyles.Left;
        _batteryPercent.Margin = new Padding(LogicalToDeviceUnits(8), 0, 0, 0);

        _batteryApply.Text = "应用";
        _batteryApply.Width = LogicalToDeviceUnits(64);
        _batteryApply.Height = LogicalToDeviceUnits(26);
        _batteryApply.Margin = new Padding(LogicalToDeviceUnits(8), 0, 0, 0);
        _batteryApply.Click += (_, _) => ApplyBattery();

        FlowLayoutPanel actions = new()
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            Margin = Padding.Empty,
        };
        actions.Controls.Add(_batteryEnabled);
        actions.Controls.Add(_batteryPercent);
        actions.Controls.Add(_batteryApply);
        layout.Controls.Add(actions, 0, 1);
        layout.SetColumnSpan(actions, 2);

        _batteryState.AutoSize = false;
        _batteryState.Dock = DockStyle.Fill;
        _batteryState.AutoEllipsis = true;
        _batteryState.ForeColor = Color.FromArgb(120, 122, 132);
        _batteryState.Font = new Font("Microsoft YaHei UI", 8.25F);
        _batteryState.Text = "当前：未读取";
        layout.Controls.Add(_batteryState, 0, 2);
        layout.SetColumnSpan(_batteryState, 2);

        _batteryCard.Padding = new Padding(LogicalToDeviceUnits(14));
        _batteryCard.Controls.Add(layout);

        LoadBatteryFieldsFromConfig();
    }

    private void LoadBatteryFieldsFromConfig()
    {
        _syncingBattery = true;
        try
        {
            BatteryChargeSettingsConfig battery = _config.BatteryCharge;
            _batteryEnabled.Checked = battery.Enabled;
            _batteryPercent.Value = Math.Clamp(
                battery.LimitPercent, BatteryChargeRules.MinPercent, BatteryChargeRules.MaxPercent);
            _batteryPercent.Enabled = battery.Enabled;
        }
        finally
        {
            _syncingBattery = false;
        }
    }

    private void ApplyBattery()
    {
        bool enabled = _batteryEnabled.Checked;
        int percent = (int)_batteryPercent.Value;
        if (!BatteryChargeRules.TryValidate(percent, out string? error))
        {
            _batteryState.Text = "参数非法：" + error;
            return;
        }

        RunHardware(
            enabled ? $"正在设置电池充电上限 {percent}%…" : "正在关闭电池充电上限…",
            () => _runtime.ApplyBatteryCharge(enabled, percent),
            () =>
            {
                LoadBatteryFieldsFromConfig();
                RefreshBatteryState("已应用");
            });
    }

    /// <summary>后台只读 EC 阈值（SAFETY §4：硬件访问不放 UI 线程）。</summary>
    private void RefreshBatteryState(string prefix)
    {
        Task.Run(() =>
        {
            Result<BatteryChargeState> read = _runtime.ReadBatteryCharge();
            string text = read.IsOk
                ? $"{prefix}：enabled={(read.Value.Enabled ? 1 : 0)}  下限 {read.Value.LowerPercent}%  " +
                  $"上限 {read.Value.UpperPercent}%"
                : $"{prefix}：读取失败 — {read.Error!.Message}";

            void Complete()
            {
                if (!IsDisposed)
                {
                    _batteryState.Text = text;
                }
            }

            if (IsDisposed)
            {
                return;
            }

            if (IsHandleCreated)
            {
                try
                {
                    BeginInvoke(Complete);
                }
                catch (InvalidOperationException)
                {
                    // 窗口在读取期间销毁，丢弃结果
                }
            }
            else
            {
                Complete();
            }
        });
    }
}
