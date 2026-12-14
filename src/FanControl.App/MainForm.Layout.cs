namespace FanControl.App;

internal sealed partial class MainForm
{
    private void BuildLayout()
    {
        _root.Dock = DockStyle.Fill;
        _root.ColumnCount = 1;
        _root.RowCount = 2;
        _root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        _root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        _root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        _root.Padding = Padding.Empty;

        foreach (Control card in new Control[] { _statusCard, _curveCard, _powerCard, _batteryCard, _logCard })
        {
            card.Dock = DockStyle.Fill;
            card.Margin = new Padding(LogicalToDeviceUnits(6));
        }

        _wideBody.Dock = DockStyle.Fill;
        _wideBody.ColumnCount = 2;
        _wideBody.RowCount = 2;
        _wideBody.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 36));
        _wideBody.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 64));
        _wideBody.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        _wideBody.RowStyles.Add(new RowStyle(SizeType.Absolute, LogicalToDeviceUnits(112)));

        _leftStack.Dock = DockStyle.Fill;
        _leftStack.ColumnCount = 1;
        _leftStack.RowCount = 3;
        _leftStack.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        _leftStack.RowStyles.Add(new RowStyle(SizeType.Absolute, LogicalToDeviceUnits(180)));
        _leftStack.RowStyles.Add(new RowStyle(SizeType.Absolute, LogicalToDeviceUnits(252)));
        _leftStack.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        _narrowBody.Dock = DockStyle.Fill;
        _narrowBody.ColumnCount = 1;
        _narrowBody.RowCount = 5;
        _narrowBody.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        for (int i = 0; i < 5; i++)
        {
            _narrowBody.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        }

        _narrowBody.AutoSize = true;
        _narrowBody.AutoSizeMode = AutoSizeMode.GrowAndShrink;

        _content.Dock = DockStyle.Fill;
        _content.Padding = new Padding(LogicalToDeviceUnits(10));
        _content.AutoSize = true;
        _content.AutoSizeMode = AutoSizeMode.GrowAndShrink;
        _content.Controls.Add(_wideBody);
        _content.Controls.Add(_narrowBody);

        _root.Controls.Add(_header, 0, 0);
        _root.Controls.Add(_content, 0, 1);
        Controls.Add(_root);
    }

    private void ApplyBreakpoint(bool force)
    {
        double scale = DeviceDpi / 96.0;
        bool wide = ClientSize.Width / scale >= 720;
        if (!force && _wide == wide)
        {
            return;
        }

        _wide = wide;
        SuspendLayout();
        _wideBody.Visible = wide;
        _narrowBody.Visible = !wide;
        _wideBody.Controls.Clear();
        _narrowBody.Controls.Clear();
        _leftStack.Controls.Clear();

        if (wide)
        {
            _leftStack.Controls.Add(_statusCard, 0, 0);
            _leftStack.Controls.Add(_powerCard, 0, 1);
            _leftStack.Controls.Add(_logCard, 0, 2);
            _wideBody.Controls.Add(_leftStack, 0, 0);
            _wideBody.SetRowSpan(_leftStack, 2);
            _wideBody.Controls.Add(_curveCard, 1, 0);
            _wideBody.Controls.Add(_batteryCard, 1, 1);
        }
        else
        {
            _narrowBody.Controls.Add(_statusCard, 0, 0);
            _narrowBody.Controls.Add(_curveCard, 0, 1);
            _narrowBody.Controls.Add(_powerCard, 0, 2);
            _narrowBody.Controls.Add(_batteryCard, 0, 3);
            _narrowBody.Controls.Add(_logCard, 0, 4);
        }

        if (wide)
        {
            AutoScroll = false;
            _root.Dock = DockStyle.Fill;
            _root.AutoSize = false;
            _root.MinimumSize = Size.Empty;
            _root.MaximumSize = Size.Empty;
            _root.RowStyles[1] = new RowStyle(SizeType.Percent, 100);
            _content.Dock = DockStyle.Fill;
            _content.AutoSize = false;
            _content.AutoSizeMode = AutoSizeMode.GrowOnly;
            foreach (Control card in new Control[] { _statusCard, _curveCard, _powerCard, _batteryCard, _logCard })
            {
                card.MinimumSize = Size.Empty;
            }
        }
        else
        {
            AutoScroll = true;
            _root.Dock = DockStyle.Top;
            _root.AutoSize = true;
            _root.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            _root.RowStyles[1] = new RowStyle(SizeType.AutoSize);
            _content.Dock = DockStyle.Top;
            _content.AutoSize = true;
            _content.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            _statusCard.MinimumSize = new Size(0, LogicalToDeviceUnits(180));
            _curveCard.MinimumSize = new Size(0, LogicalToDeviceUnits(300));
            _powerCard.MinimumSize = new Size(0, LogicalToDeviceUnits(212));
            _batteryCard.MinimumSize = new Size(0, LogicalToDeviceUnits(112));
            _logCard.MinimumSize = new Size(0, LogicalToDeviceUnits(150));
        }

        SetPowerFieldWidth(wide);
        ResumeLayout(true);
        PerformLayout();

        if (!wide)
        {
            UpdateNarrowWidth();
        }
    }

    /// <summary>
    /// 窄屏下把根容器宽度钉在可视宽度（AutoSize 只负责高度），
    /// 否则内容的首选宽度会让根容器宽于窗口，出现横向滚动/右侧裁切。
    /// </summary>
    private void UpdateNarrowWidth()
    {
        if (_wide != false)
        {
            return;
        }

        int scrollbar = SystemInformation.VerticalScrollBarWidth;
        int width = Math.Max(LogicalToDeviceUnits(320), ClientSize.Width - scrollbar);
        Size fixedWidth = new(width, 0);
        if (_root.MinimumSize != fixedWidth)
        {
            SuspendLayout();
            _root.MinimumSize = fixedWidth;
            _root.MaximumSize = fixedWidth;
            ResumeLayout(true);
            PerformLayout();
        }
    }

    private void SetPowerFieldWidth(bool wide)
    {
        int width = LogicalToDeviceUnits(wide ? 96 : 140);
        _pl1.Width = width;
        _pl2.Width = width;
        _plSeconds.Width = width;
    }
}
