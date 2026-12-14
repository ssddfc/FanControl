using System.Drawing.Drawing2D;

namespace FanControl.App.Ui;

/// <summary>
/// 拟物开关：凹槽轨道（上暗下亮的渐变 + 内阴影高光）+ 带投影的凸起圆钮。
/// 保留 CheckBox 语义（Checked / CheckedChanged / 键盘空格），勾选切换有滑动动画。
/// </summary>
internal sealed class ToggleSwitch : CheckBox
{
    private readonly System.Windows.Forms.Timer _animation;
    private float _position;
    private bool _initialized;
    private bool _hover;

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
        _animation = new System.Windows.Forms.Timer { Interval = 16 };
        _animation.Tick += (_, _) => Tick();
    }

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
        Invalidate();
    }

    protected override void OnCheckedChanged(EventArgs e)
    {
        base.OnCheckedChanged(e);
        if (IsHandleCreated)
        {
            _animation.Start();
        }
        else
        {
            _position = Checked ? 1f : 0f;
        }

        Invalidate();
    }

    private void Tick()
    {
        float target = Checked ? 1f : 0f;
        float delta = target - _position;
        if (Math.Abs(delta) < 0.03f)
        {
            _position = target;
            _animation.Stop();
        }
        else
        {
            _position += delta * 0.28f;
        }

        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs pevent)
    {
        Graphics g = pevent.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;

        int height = Math.Max(10, Height);
        int width = Math.Max(20, Width);
        if (!_initialized || !_animation.Enabled)
        {
            _initialized = true;
            if (!_animation.Enabled)
            {
                _position = Checked ? 1f : 0f;
            }
        }

        float scale = DeviceDpi / 96f;
        RectangleF track = new(0, 0, width - 1, height - 1);
        float radius = height / 2f;

        // 凹槽轨道：垂直渐变 + 内阴影（顶部压暗、底部提亮）。
        Color top = Enabled
            ? Blend(Color.FromArgb(172, 178, 188), Color.FromArgb(10, 92, 196), _position)
            : Color.FromArgb(214, 218, 226);
        Color bottom = Enabled
            ? Blend(Color.FromArgb(208, 213, 222), Color.FromArgb(84, 162, 244), _position)
            : Color.FromArgb(232, 235, 240);
        if (_hover && Enabled)
        {
            top = Lighten(top, 0.06f);
            bottom = Lighten(bottom, 0.08f);
        }

        using (GraphicsPath path = RoundedRect(track, radius))
        {
            using (LinearGradientBrush trackBrush = new(track, top, bottom, 90f))
            {
                g.FillPath(trackBrush, path);
            }

            // 内阴影：沿内侧画暗边，形成凹进去的感觉。
            RectangleF inner = RectangleF.Inflate(track, -1.2f * scale, -1.2f * scale);
            using GraphicsPath innerPath = RoundedRect(inner, radius - 1.2f * scale);
            using (Pen topShadow = new(Color.FromArgb(46, 0, 0, 0), 1.1f * scale))
            {
                g.DrawPath(topShadow, innerPath);
            }
        }

        // 凸起圆钮：先画投影，再画白到浅灰的渐变与细边，圆钮比轨道矮一圈，四周留出凹槽边。
        int knob = Math.Max(4, height - (int)Math.Round(6 * scale));
        float knobX = 3f * scale + (width - knob - 6f * scale) * _position;
        float knobY = (height - knob) / 2f;

        using (SolidBrush shadowBrush = new(Color.FromArgb(64, 0, 0, 0)))
        {
            g.FillEllipse(shadowBrush, knobX, knobY + 1.6f * scale, knob, knob);
        }

        RectangleF knobRect = new(knobX, knobY, knob, knob);
        using (LinearGradientBrush knobBrush = new(
                   new PointF(knobRect.Left, knobRect.Top),
                   new PointF(knobRect.Left, knobRect.Bottom),
                   Color.White,
                   Color.FromArgb(238, 240, 244)))
        {
            g.FillEllipse(knobBrush, knobRect);
        }

        using (Pen knobBorder = new(Color.FromArgb(80, 90, 100, 112), 1f * scale))
        {
            g.DrawEllipse(knobBorder, knobRect);
        }
    }

    private static Color Blend(Color from, Color to, float amount)
    {
        amount = Math.Clamp(amount, 0f, 1f);
        return Color.FromArgb(
            (int)Math.Round(from.R + (to.R - from.R) * amount),
            (int)Math.Round(from.G + (to.G - from.G) * amount),
            (int)Math.Round(from.B + (to.B - from.B) * amount));
    }

    private static Color Lighten(Color color, float amount) => Color.FromArgb(
        color.A,
        Math.Min(255, (int)Math.Round(color.R + (255 - color.R) * amount)),
        Math.Min(255, (int)Math.Round(color.G + (255 - color.G) * amount)),
        Math.Min(255, (int)Math.Round(color.B + (255 - color.B) * amount)));

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _animation.Dispose();
        }

        base.Dispose(disposing);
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
