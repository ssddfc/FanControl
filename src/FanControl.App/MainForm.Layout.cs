using FanControl.App.Ui;

namespace FanControl.App;

internal sealed partial class MainForm
{
    private const int WideBreakpoint = 760;
    private const int StatusBarHeight = 100;

    private void BuildLayout()
    {
        _root.BackColor = AppTheme.Window;
        _root.Dock = DockStyle.Fill;
        _root.ColumnCount = 1;
        _root.RowCount = 3;
        _root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        _root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        _root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        _root.RowStyles.Add(new RowStyle(SizeType.Absolute, LogicalToDeviceUnits(StatusBarHeight)));
        _root.Padding = Padding.Empty;

        _wideBody.Dock = DockStyle.Fill;
        _wideBody.ColumnCount = 2;
        _wideBody.RowCount = 1;
        _wideBody.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 62));
        _wideBody.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 38));
        _wideBody.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        _rightStack.Dock = DockStyle.Fill;
        _rightStack.ColumnCount = 1;
        _rightStack.RowCount = 2;
        _rightStack.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        _rightStack.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
        _rightStack.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
        _rightStack.BackColor = AppTheme.Window;

        _narrowBody.Dock = DockStyle.Top;
        _narrowBody.ColumnCount = 1;
        _narrowBody.RowCount = 3;
        _narrowBody.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        for (int i = 0; i < 3; i++)
        {
            _narrowBody.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        }

        _narrowBody.AutoSize = true;
        _narrowBody.AutoSizeMode = AutoSizeMode.GrowAndShrink;
        _narrowBody.BackColor = AppTheme.Window;
        _wideBody.BackColor = AppTheme.Window;

        foreach (Control card in new Control[] { _curveCard, _powerCard, _batteryCard })
        {
            card.Dock = DockStyle.Fill;
            card.Margin = new Padding(LogicalToDeviceUnits(8));
        }

        _rightStack.Margin = new Padding(LogicalToDeviceUnits(8));
        _rightStack.Padding = Padding.Empty;

        _content.BackColor = AppTheme.Window;
        _content.Dock = DockStyle.Fill;
        _content.Padding = new Padding(LogicalToDeviceUnits(12), 0, LogicalToDeviceUnits(12), LogicalToDeviceUnits(4));
        _content.AutoScroll = false;
        _content.Controls.Add(_wideBody);
        _content.Controls.Add(_narrowBody);

        _wideBody.Controls.Add(_curveCard, 0, 0);
        _wideBody.Controls.Add(_rightStack, 1, 0);
        _rightStack.Controls.Add(_powerCard, 0, 0);
        _rightStack.Controls.Add(_batteryCard, 0, 1);
        _narrowBody.Visible = false;

        _root.Controls.Add(_header, 0, 0);
        _root.Controls.Add(_content, 0, 1);
        _root.Controls.Add(_statusBar, 0, 2);
        Controls.Add(_root);
    }

    /// <summary>
    /// 断点在「宽：两栏」与「窄：单栏滚动」之间切换。只在窗口处于正常状态时调用，
    /// 最小化期间不重排，避免切回时出现内容溢出/错位。
    /// </summary>
    private void ApplyBreakpoint(bool force)
    {
        if (!IsHandleCreated || WindowState == FormWindowState.Minimized)
        {
            return;
        }

        double scale = DeviceDpi / 96.0;
        bool wide = ClientSize.Width / scale >= WideBreakpoint;
        if (!force && _wide == wide)
        {
            return;
        }

        _wide = wide;
        SuspendLayout();
        ConfigureHeaderLayout(wide);
        _wideBody.Visible = wide;
        _narrowBody.Visible = !wide;
        _wideBody.Controls.Clear();
        _narrowBody.Controls.Clear();
        _rightStack.Controls.Clear();

        if (wide)
        {
            _wideBody.Controls.Add(_curveCard, 0, 0);
            _wideBody.Controls.Add(_rightStack, 1, 0);
            _rightStack.Controls.Add(_powerCard, 0, 0);
            _rightStack.Controls.Add(_batteryCard, 0, 1);
            _curveCard.MinimumSize = Size.Empty;
            _powerCard.MinimumSize = Size.Empty;
            _batteryCard.MinimumSize = Size.Empty;
            _content.AutoScroll = false;
        }
        else
        {
            _narrowBody.Controls.Add(_curveCard, 0, 0);
            _narrowBody.Controls.Add(_powerCard, 0, 1);
            _narrowBody.Controls.Add(_batteryCard, 0, 2);
            _curveCard.MinimumSize = new Size(0, LogicalToDeviceUnits(360));
            _powerCard.MinimumSize = new Size(0, LogicalToDeviceUnits(210));
            _batteryCard.MinimumSize = new Size(0, LogicalToDeviceUnits(168));
            _content.AutoScroll = true;
        }

        _root.RowStyles[2] = new RowStyle(SizeType.Absolute, LogicalToDeviceUnits(StatusBarHeight));
        ResumeLayout(true);
        PerformLayout();
        _editor.Invalidate();
    }

}
