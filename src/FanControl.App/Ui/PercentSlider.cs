using System.ComponentModel;
using System.Drawing.Drawing2D;

namespace FanControl.App.Ui;

/// <summary>极简百分比滑块：拖动 / 点击 / 方向键调整；悬停与拖动时拇指放大（动画）。</summary>
internal sealed class PercentSlider : Control
{
    private readonly System.Windows.Forms.Timer _animation;
    private int _minimum = 80;
    private int _maximum = 100;
    private int _value = 80;
    private bool _dragging;
    private bool _hover;
    private float _emphasis;

    public PercentSlider()
    {
        SetStyle(
            ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
            ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
            ControlStyles.SupportsTransparentBackColor | ControlStyles.Selectable, true);
        TabStop = true;
        Cursor = Cursors.Hand;
        BackColor = Color.Transparent;
        Height = 28;
        _animation = new System.Windows.Forms.Timer { Interval = 16 };
        _animation.Tick += (_, _) => Tick();
    }

    public event EventHandler? ValueChanged;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int Minimum
    {
        get => _minimum;
        set
        {
            _minimum = value;
            if (_maximum < _minimum)
            {
                _maximum = _minimum;
            }

            Value = _value;
            Invalidate();
        }
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int Maximum
    {
        get => _maximum;
        set
        {
            _maximum = Math.Max(value, _minimum);
            Value = _value;
            Invalidate();
        }
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int Value
    {
        get => _value;
        set
        {
            int clamped = Math.Clamp(value, _minimum, _maximum);
            if (clamped == _value)
            {
                return;
            }

            _value = clamped;
            Invalidate();
            ValueChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    protected override void OnEnabledChanged(EventArgs e)
    {
        base.OnEnabledChanged(e);
        Invalidate();
    }

    protected override bool IsInputKey(Keys keyData) =>
        keyData is Keys.Left or Keys.Right ? true : base.IsInputKey(keyData);

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.KeyCode == Keys.Left)
        {
            Value -= 1;
            e.Handled = true;
        }
        else if (e.KeyCode == Keys.Right)
        {
            Value += 1;
            e.Handled = true;
        }
    }

    protected override void OnMouseEnter(EventArgs e)
    {
        base.OnMouseEnter(e);
        _hover = true;
        StartAnimation();
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        _hover = false;
        StartAnimation();
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button == MouseButtons.Left && Enabled)
        {
            _dragging = true;
            Capture = true;
            Focus();
            SetFromX(e.X);
            StartAnimation();
        }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (_dragging)
        {
            SetFromX(e.X);
        }
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (_dragging)
        {
            _dragging = false;
            Capture = false;
            StartAnimation();
        }
    }

    private void StartAnimation()
    {
        if (!_animation.Enabled)
        {
            _animation.Start();
        }
    }

    private void Tick()
    {
        float target = (_hover || _dragging) && Enabled ? 1f : 0f;
        float delta = target - _emphasis;
        if (Math.Abs(delta) < 0.03f)
        {
            _emphasis = target;
            _animation.Stop();
        }
        else
        {
            _emphasis += delta * 0.25f;
        }

        Invalidate();
    }

    private void SetFromX(int x)
    {
        float scale = DeviceDpi / 96f;
        int pad = (int)Math.Round(9 * scale);
        int trackWidth = Math.Max(1, Width - pad * 2);
        double ratio = (x - pad) / (double)trackWidth;
        ratio = Math.Clamp(ratio, 0.0, 1.0);
        Value = _minimum + (int)Math.Round(ratio * (_maximum - _minimum));
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;

        float scale = DeviceDpi / 96f;
        int pad = (int)Math.Round(9 * scale);
        int trackHeight = Math.Max(3, (int)Math.Round(4 * scale));
        int trackTop = (Height - trackHeight) / 2;
        int trackLeft = pad;
        int trackWidth = Math.Max(1, Width - pad * 2);
        RectangleF track = new(trackLeft, trackTop, trackWidth, trackHeight);

        Color offColor = Enabled ? Color.FromArgb(224, 228, 235) : Color.FromArgb(236, 238, 243);
        Color onColor = Enabled ? AppTheme.Accent : Color.FromArgb(180, 194, 214);
        using (GraphicsPath trackPath = RoundedRect(track, trackHeight / 2f))
        using (SolidBrush offBrush = new(offColor))
        {
            g.FillPath(offBrush, trackPath);
        }

        double ratio = (_maximum - _minimum) <= 0
            ? 0
            : (_value - _minimum) / (double)(_maximum - _minimum);
        int thumbDiameter = (int)Math.Round((18 + 2 * _emphasis) * scale);
        int thumbX = trackLeft + (int)Math.Round(trackWidth * ratio);

        if (thumbX > trackLeft)
        {
            RectangleF filled = new(trackLeft, trackTop, thumbX - trackLeft, trackHeight);
            using GraphicsPath fillPath = RoundedRect(filled, trackHeight / 2f);
            using SolidBrush fillBrush = new(onColor);
            g.FillPath(fillBrush, fillPath);
        }

        int thumbY = (Height - thumbDiameter) / 2;
        RectangleF thumb = new(thumbX - (thumbDiameter / 2f), thumbY, thumbDiameter, thumbDiameter);
        using (SolidBrush thumbBrush = new(Color.White))
        using (Pen thumbPen = new(onColor, Math.Max(1.5f, 2f * scale)))
        {
            g.FillEllipse(thumbBrush, thumb);
            g.DrawEllipse(thumbPen, thumb);
        }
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
