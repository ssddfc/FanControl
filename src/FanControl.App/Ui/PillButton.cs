using System.ComponentModel;
using System.Drawing.Drawing2D;

namespace FanControl.App.Ui;

/// <summary>
/// 圆角按钮：主按钮为强调蓝实心，其余为白底细边框；悬停/按下只有即时颜色变化，没有过渡动画。
/// 保留 Button 基类（Keyboard 激活、Enabled、Click 等语义不变）。
/// </summary>
internal sealed class PillButton : Button
{
    private bool _hover;
    private bool _pressed;

    public PillButton()
    {
        SetStyle(
            ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
            ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
            ControlStyles.SupportsTransparentBackColor, true);
        BackColor = Color.Transparent;
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
        Cursor = Cursors.Hand;
        Font = AppTheme.BodyFont();
        UseVisualStyleBackColor = false;
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool Primary { get; set; }

    protected override void OnMouseEnter(EventArgs e)
    {
        base.OnMouseEnter(e);
        _hover = true;
        Invalidate();
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        _hover = false;
        _pressed = false;
        Invalidate();
    }

    protected override void OnMouseDown(MouseEventArgs mevent)
    {
        base.OnMouseDown(mevent);
        if (mevent.Button == MouseButtons.Left)
        {
            _pressed = true;
            Invalidate();
        }
    }

    protected override void OnMouseUp(MouseEventArgs mevent)
    {
        base.OnMouseUp(mevent);
        _pressed = false;
        Invalidate();
    }

    protected override void OnEnabledChanged(EventArgs e)
    {
        base.OnEnabledChanged(e);
        Invalidate();
    }

    protected override void OnTextChanged(EventArgs e)
    {
        base.OnTextChanged(e);
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        FillSurfaceBackground(g);
        float scale = DeviceDpi / 96f;
        RectangleF rect = new(0, 0, Math.Max(1, Width - 1), Math.Max(1, Height - 1));
        float radius = Math.Min(rect.Height / 2f, 9f * scale);
        int pressedOffset = _pressed ? (int)Math.Round(1 * scale) : 0;

        Color back;
        Color fore;
        if (!Enabled)
        {
            back = Primary ? Color.FromArgb(176, 199, 224) : Color.FromArgb(246, 246, 249);
            fore = Primary ? Color.White : AppTheme.TextTertiary;
        }
        else if (Primary)
        {
            back = _pressed ? AppTheme.AccentDown : _hover ? AppTheme.AccentHover : AppTheme.Accent;
            fore = Color.White;
        }
        else
        {
            back = _pressed ? AppTheme.Down : _hover ? AppTheme.Hover : AppTheme.Surface;
            fore = AppTheme.Text;
        }

        using (GraphicsPath path = RoundedRect(rect, radius))
        using (SolidBrush brush = new(back))
        {
            g.FillPath(brush, path);
            if (!Primary && Enabled)
            {
                using Pen border = new(AppTheme.ControlBorder, Math.Max(1f, scale));
                g.DrawPath(border, path);
            }
        }

        using StringFormat format = new()
        {
            Alignment = StringAlignment.Center,
            LineAlignment = StringAlignment.Center,
            FormatFlags = StringFormatFlags.NoWrap,
            Trimming = StringTrimming.EllipsisCharacter,
        };
        using SolidBrush textBrush = new(fore);
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
        g.DrawString(Text, Font, textBrush, new RectangleF(0, pressedOffset, Width, Height), format);
    }

    private void FillSurfaceBackground(Graphics g)
    {
        Color background = AppTheme.Window;
        for (Control? parent = Parent; parent is not null; parent = parent.Parent)
        {
            if (parent.BackColor.A == 255)
            {
                background = parent.BackColor;
                break;
            }
        }

        using SolidBrush brush = new(background);
        g.FillRectangle(brush, ClientRectangle);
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
