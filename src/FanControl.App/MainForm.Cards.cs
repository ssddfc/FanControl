namespace FanControl.App;

internal sealed partial class MainForm
{
    private void BuildStatusCard()
    {
        TableLayoutPanel layout = new() { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2 };
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, LogicalToDeviceUnits(26)));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        layout.Controls.Add(CardTitle("状态"), 0, 0);

        _statusText.AutoSize = false;
        _statusText.Dock = DockStyle.Fill;
        _statusText.Margin = new Padding(0, LogicalToDeviceUnits(4), 0, 0);
        layout.Controls.Add(_statusText, 0, 1);

        _statusCard.Padding = new Padding(LogicalToDeviceUnits(18));
        _statusCard.Controls.Add(layout);
    }

    private void BuildLogCard()
    {
        TableLayoutPanel layout = new() { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2 };
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, LogicalToDeviceUnits(26)));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        layout.Controls.Add(CardTitle("运行日志"), 0, 0);

        _logList.Dock = DockStyle.Fill;
        _logList.BorderStyle = BorderStyle.None;
        _logList.HorizontalScrollbar = true;
        _logList.Font = new Font("Consolas", 8.5F);
        _logList.IntegralHeight = false;
        layout.Controls.Add(_logList, 0, 1);

        _logCard.Padding = new Padding(LogicalToDeviceUnits(14));
        _logCard.Controls.Add(layout);
    }
}
