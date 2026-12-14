namespace FanControl.App.Ui;

/// <summary>运行日志窗口：主窗口不再堆放日志卡片，点「运行日志」打开这里。</summary>
internal sealed class LogWindow : Form
{
    public LogWindow(IEnumerable<string> lines)
    {
        Text = "运行日志";
        StartPosition = FormStartPosition.CenterParent;
        AutoScaleMode = AutoScaleMode.Dpi;
        BackColor = AppTheme.Surface;
        Font = AppTheme.BodyFont();
        MinimumSize = new Size(560, 360);
        ClientSize = new Size(820, 520);
        ShowInTaskbar = false;
        MinimizeBox = false;
        KeyPreview = true;

        ListBox list = new()
        {
            Dock = DockStyle.Fill,
            BorderStyle = BorderStyle.None,
            Font = new Font("Consolas", 9F),
            IntegralHeight = false,
            BackColor = AppTheme.Surface,
            ForeColor = AppTheme.Text,
            HorizontalScrollbar = true,
        };
        foreach (string line in lines)
        {
            list.Items.Add(line);
        }

        Controls.Add(list);
        Padding = new Padding(16);
        KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Escape)
            {
                Close();
            }
        };
    }
}
