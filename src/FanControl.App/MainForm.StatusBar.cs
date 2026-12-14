using FanControl.Abstractions;
using FanControl.App.Ui;
using FanControl.Domain;
using FanControl.Drivers;

namespace FanControl.App;

internal sealed partial class MainForm
{
    private void BuildStatusBar()
    {
        _statusBar.Dock = DockStyle.Fill;
        _statusBar.BackColor = AppTheme.Surface;
        _statusBar.Padding = new Padding(
            LogicalToDeviceUnits(20), LogicalToDeviceUnits(9), LogicalToDeviceUnits(20), LogicalToDeviceUnits(9));
        _statusBar.Paint += (_, e) =>
        {
            using Pen pen = new(AppTheme.Border);
            e.Graphics.DrawLine(pen, 0, 0, _statusBar.Width, 0);
        };

        TableLayoutPanel layout = new() { Dock = DockStyle.Fill, ColumnCount = 4, RowCount = 2 };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        _statusDot.Size = new Size(LogicalToDeviceUnits(14), LogicalToDeviceUnits(14));
        _statusDot.Anchor = AnchorStyles.Left;
        _statusDot.Margin = new Padding(0, 0, LogicalToDeviceUnits(10), 0);

        _statusText.AutoSize = false;
        _statusText.Dock = DockStyle.Fill;
        _statusText.AutoEllipsis = true;
        _statusText.Font = AppTheme.BodyFont();
        _statusText.ForeColor = AppTheme.Text;
        _statusText.TextAlign = ContentAlignment.MiddleLeft;
        _statusText.Margin = Padding.Empty;
        _statusText.Text = "未运行 · 未控制";

        _statusInfo.AutoSize = false;
        _statusInfo.Dock = DockStyle.Fill;
        _statusInfo.AutoEllipsis = true;
        _statusInfo.Font = AppTheme.SmallFont();
        _statusInfo.ForeColor = AppTheme.TextSecondary;
        _statusInfo.TextAlign = ContentAlignment.MiddleLeft;
        _statusInfo.Margin = Padding.Empty;
        _statusInfo.Text = "点击右侧「读取」获取 PL、电池与充电上限";

        _plWatchdog.AutoSize = true;
        _plWatchdog.Anchor = AnchorStyles.Right;
        _plWatchdog.Font = AppTheme.SmallFont();
        _plWatchdog.ForeColor = AppTheme.TextTertiary;
        _plWatchdog.TextAlign = ContentAlignment.MiddleRight;
        _plWatchdog.Margin = new Padding(LogicalToDeviceUnits(12), LogicalToDeviceUnits(4), 0, 0);
        _plWatchdog.Text = "看门狗：未锁定";

        TableLayoutPanel infoRow = new() { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = Padding.Empty };
        infoRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        infoRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        infoRow.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        infoRow.Controls.Add(_statusInfo, 0, 0);
        infoRow.Controls.Add(_plWatchdog, 1, 0);

        TableLayoutPanel textStack = new() { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, Margin = Padding.Empty };
        textStack.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        textStack.RowStyles.Add(new RowStyle(SizeType.Percent, 55));
        textStack.RowStyles.Add(new RowStyle(SizeType.Percent, 45));
        textStack.Controls.Add(_statusText, 0, 0);
        textStack.Controls.Add(infoRow, 0, 1);

        _readButton.Text = "读取";
        _readButton.Width = LogicalToDeviceUnits(76);
        _readButton.Height = LogicalToDeviceUnits(32);
        _readButton.Anchor = AnchorStyles.Right;
        _readButton.Margin = new Padding(LogicalToDeviceUnits(14), 0, 0, 0);
        AppTheme.StyleButton(_readButton, primary: true);
        _readButton.Click += (_, _) => ReadAllState();

        _logButton.Text = "运行日志";
        _logButton.Width = LogicalToDeviceUnits(72);
        _logButton.Height = LogicalToDeviceUnits(32);
        _logButton.Anchor = AnchorStyles.Right;
        _logButton.Margin = new Padding(LogicalToDeviceUnits(12), 0, 0, 0);
        AppTheme.StyleButton(_logButton);
        _logButton.Click += (_, _) => OpenLogWindow();

        layout.SetRowSpan(_statusDot, 2);
        layout.SetRowSpan(textStack, 2);
        layout.SetRowSpan(_logButton, 2);
        layout.SetRowSpan(_readButton, 2);
        layout.Controls.Add(_statusDot, 0, 0);
        layout.Controls.Add(textStack, 1, 0);
        layout.Controls.Add(_logButton, 2, 0);
        layout.Controls.Add(_readButton, 3, 0);

        _statusBar.Controls.Add(layout);
    }

    /// <summary>唯一的状态读取入口：一次读 PL（MSR）、EC 充电上限、Windows 电量/电源，结果显示在状态栏。</summary>
    private void ReadAllState()
    {
        if (_applying || _powerBusy)
        {
            AddLog("正在处理，请稍候");
            return;
        }

        _powerBusy = true;
        UpdateInteractive();
        _statusInfo.Text = "正在读取…";

        Task.Run(() =>
        {
            string plText = "PL 不可用";
            PowerLimitState? power = null;

            Result<MsrPowerLimit> created = MsrPowerLimit.Create();
            if (created.IsOk)
            {
                using MsrPowerLimit msr = created.Value;
                Result<PowerLimitState> read = msr.Read();
                if (read.IsOk)
                {
                    power = read.Value;
                    plText = $"PL {read.Value.Pl1Watts:0.#} / {read.Value.Pl2Watts:0.#} W · {read.Value.DurationSeconds:0.#} s";
                }
                else
                {
                    plText = "PL 读取失败：" + read.Error!.Message;
                }
            }
            else
            {
                plText = "PL 不可用：" + created.Error!.Message;
            }

            Result<BatteryChargeState> ec = _runtime.ReadBatteryCharge();
            string limitText = ec.IsOk
                ? (ec.Value.Enabled ? $"充电上限 {ec.Value.LowerPercent}%" : "充电上限 关闭")
                : "充电上限 读取失败：" + ec.Error!.Message;

            PowerStatus status = SystemInformation.PowerStatus;
            float percent = status.BatteryLifePercent;
            string batteryText = percent >= 0f && percent <= 1.001f ? $"{percent * 100:0}%" : "电量未知";
            string acText = status.PowerLineStatus == PowerLineStatus.Online ? "已接电源" : "电池供电";

            string line =
                $"{DateTime.Now:HH:mm:ss} 已读取 · {plText} · 电池 {batteryText}（{acText}）· {limitText}";

            void Complete()
            {
                if (IsDisposed)
                {
                    return;
                }

                _powerBusy = false;
                _lastReadPower = power;
                _statusInfo.Text = line;
                AddLog(line);
                UpdateInteractive();
                RefreshPowerLabels();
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
