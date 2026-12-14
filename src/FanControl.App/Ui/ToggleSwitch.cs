using System.Drawing.Drawing2D;

namespace FanControl.App.Ui;

/// <summary>
/// 简洁开关：纯色轨道 + 带细边的白色圆钮，没有滑动动画和投影。
/// 保留 CheckBox 语义（Checked / CheckedChanged / 键盘空格）。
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

        int height = Math.Max(10, Height);
        int width = Math.Max(20, Width);
        RectangleF track = new(0, 0, width - 1, height - 1);
        float radius = height / 2f;

        Color trackColor = !Enabled
            ? Color.FromArgb(228, 231, 236)
            : Checked ? AppTheme.Accent : Color.FromArgb(190, 195, 204);
        using (GraphicsPath path = RoundedRect(track, radius))
        using (SolidBrush brush = new(trackColor))
        {
            g.FillPath(brush, path);
        }

        float scale = DeviceDpi / 96f;
        int margin = (int)Math.Round(4 * scale);
        int knob = Math.Max(4, height - margin * 2);
        float knobX = Checked ? width - knob - margin - 1 : margin;
        float knobY = (height - knob) / 2f;

        RectangleF knobRect = new(knobX, knobY, knob, knob);
        using (SolidBrush knobBrush = new(Color.White))
        {
            g.FillEllipse(knobBrush, knobRect);
        }

        using (Pen knobBorder = new(Color.FromArgb(190, 194, 202), Math.Max(1f, scale)))
        {
            g.DrawEllipse(knobBorder, knobRect);
        }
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
