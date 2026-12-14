using System.Drawing.Drawing2D;

namespace FanControl.App.Ui;

/// <summary>
/// Windows 11 风格开关（只画开关本体；说明文字由旁边的 Label 负责，避免自定义绘制里处理文字度量）。
/// 保留 CheckBox 语义：Checked / CheckedChanged / 键盘空格。
/// </summary>
internal sealed class ToggleSwitch : CheckBox
{
    public ToggleSwitch()
    {
        SetStyle(
            ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
            ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
            ControlStyles.SupportsTransparentBackColor, true);
        AutoSize = false;
        BackColor = Color.Transparent;
        ForeColor = AppTheme.Text;
        Cursor = Cursors.Hand;
        Text = string.Empty;
    }

    protected override void OnCheckedChanged(EventArgs e)
    {
        base.OnCheckedChanged(e);
        Invalidate();
    }

    protected override void OnEnabledChanged(EventArgs e)
    {
        base.OnEnabledChanged(e);
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs pevent)
    {
        Graphics g = pevent.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;

        int height = Math.Max(8, Height);
        int width = Math.Max(16, Width);
        RectangleF track = new(0, 0, width - 1, height - 1);
        float radius = height / 2f;

        Color trackColor = !Enabled
            ? Color.FromArgb(230, 232, 238)
            : Checked ? AppTheme.Accent : Color.FromArgb(198, 203, 212);
        using (GraphicsPath path = RoundedRect(track, radius))
        using (SolidBrush brush = new(trackColor))
        {
            g.FillPath(brush, path);
        }

        int knob = Math.Max(4, height - 4);
        int knobX = Checked ? width - knob - 2 : 2;
        int knobY = 2;
        using SolidBrush knobBrush = new(Color.White);
        g.FillEllipse(knobBrush, knobX, knobY, knob, knob);
    }

    private static GraphicsPath RoundedRect(RectangleF rect, float radius)
    {
        GraphicsPath path = new();
        float d = Math.Min(radius * 2, Math.Min(rect.Width, rect.Height));
        if (d <= 0.5f)
        {
            path.AddRectangle(rect);
            return path;
        }

        path.AddArc(rect.Left, rect.Top, d, d, 180, 90);
        path.AddArc(rect.Right - d, rect.Top, d, d, 270, 90);
        path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
        path.AddArc(rect.Left, rect.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }
}
