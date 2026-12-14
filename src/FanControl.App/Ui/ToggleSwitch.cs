using System.Drawing.Drawing2D;

namespace FanControl.App.Ui;

/// <summary>
/// Windows 11 / iOS 风格开关（只画开关本体；说明文字由旁边的 Label 负责）。
/// 保留 CheckBox 语义：Checked / CheckedChanged / 键盘空格；勾选切换有顺滑滑动动画。
/// </summary>
internal sealed class ToggleSwitch : CheckBox
{
    private readonly System.Windows.Forms.Timer _animation;
    private float _position;
    private bool _initialized;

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

        int height = Math.Max(8, Height);
        int width = Math.Max(16, Width);
        if (!_initialized || !_animation.Enabled)
        {
            _initialized = true;
            float settleTarget = Checked ? 1f : 0f;
            if (!_animation.Enabled)
            {
                _position = settleTarget;
            }
        }

        RectangleF track = new(0, 0, width - 1, height - 1);
        float radius = height / 2f;

        Color offColor = Enabled ? Color.FromArgb(198, 203, 212) : Color.FromArgb(230, 232, 238);
        Color onColor = Enabled ? AppTheme.Accent : Color.FromArgb(190, 205, 224);
        Color trackColor = Blend(offColor, onColor, _position);
        using (GraphicsPath path = RoundedRect(track, radius))
        using (SolidBrush brush = new(trackColor))
        {
            g.FillPath(brush, path);
        }

        int knob = Math.Max(4, height - 4);
        float knobX = 2 + (width - knob - 4) * _position;
        int knobY = 2;
        using SolidBrush knobBrush = new(Color.White);
        g.FillEllipse(knobBrush, knobX, knobY, knob, knob);
    }

    private static Color Blend(Color from, Color to, float amount)
    {
        amount = Math.Clamp(amount, 0f, 1f);
        return Color.FromArgb(
            (int)Math.Round(from.R + (to.R - from.R) * amount),
            (int)Math.Round(from.G + (to.G - from.G) * amount),
            (int)Math.Round(from.B + (to.B - from.B) * amount));
    }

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
