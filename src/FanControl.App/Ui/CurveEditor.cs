using System.Drawing.Drawing2D;
using FanControl.Abstractions;

namespace FanControl.App.Ui;

/// <summary>
/// 风扇曲线编辑器：点击空白加点、拖动点、右键删除、悬停显示坐标。
/// 编辑只改内存，由外层点击“应用”后再写配置；上下限与 90°C 温度墙按现有策略绘制。
/// 绘制在 partial 文件中，动画只驱动“当前工作点”，闲时停表。
/// </summary>
internal sealed partial class CurveEditor : Control
{
    public const double MinTemp = 30;
    public const double MaxTemp = 100;
    public const int MinRpm = 1000;
    public const int MaxRpm = 7163;
    public const double TempWall = 90;
    public const int MinPoints = 2;
    public const int MaxPoints = 12;

    private readonly List<PointF> _points = new();
    private readonly System.Windows.Forms.Timer _animation;

    private int _hoverIndex = -1;
    private int _dragIndex = -1;

    private double _liveCelsius = double.NaN;
    private int _liveTarget;
    private double _animatedCelsius = double.NaN;
    private double _animatedRpm = double.NaN;

    public CurveEditor()
    {
        DoubleBuffered = true;
        ResizeRedraw = true;
        BackColor = Color.White;
        SetStyle(
            ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
            ControlStyles.UserPaint | ControlStyles.ResizeRedraw,
            true);

        _animation = new System.Windows.Forms.Timer { Interval = 16 };
        _animation.Tick += (_, _) => TickAnimation();
    }

    public event EventHandler? PointsChanged;

    public int PointCount => _points.Count;

    public IReadOnlyList<FanCurvePointConfig> GetPoints() =>
        _points.Select(p => new FanCurvePointConfig(p.X, (int)Math.Round(p.Y))).ToList();

    public void SetPoints(IEnumerable<FanCurvePointConfig> points)
    {
        _points.Clear();
        foreach (FanCurvePointConfig point in points)
        {
            _points.Add(new PointF((float)point.Celsius, point.Rpm));
        }

        _points.Sort((a, b) => a.X.CompareTo(b.X));
        _hoverIndex = -1;
        _dragIndex = -1;
        Invalidate();
    }

    /// <summary>实时工作点：当前温度与当前目标转速。</summary>
    public void SetLive(double celsius, int? targetRpm)
    {
        _liveCelsius = celsius;
        if (targetRpm is { } rpm)
        {
            _liveTarget = rpm;
        }

        if (!_animation.Enabled)
        {
            _animation.Start();
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _animation.Dispose();
            DisposeResources();
        }

        base.Dispose(disposing);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        int hit = HitTest(e.Location);

        if (e.Button == MouseButtons.Right)
        {
            if (hit >= 0 && _points.Count > MinPoints)
            {
                _points.RemoveAt(hit);
                _hoverIndex = -1;
                PointsChanged?.Invoke(this, EventArgs.Empty);
                Invalidate();
            }

            return;
        }

        if (e.Button != MouseButtons.Left)
        {
            return;
        }

        if (hit >= 0)
        {
            _dragIndex = hit;
            Capture = true;
            return;
        }

        if (_points.Count < MaxPoints && PlotRect.Contains(e.Location))
        {
            AddPointAt(e.Location);
        }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);

        if (_dragIndex >= 0)
        {
            MovePoint(_dragIndex, e.Location);
            return;
        }

        int hit = HitTest(e.Location);
        if (hit != _hoverIndex)
        {
            _hoverIndex = hit;
            Cursor = hit >= 0 ? Cursors.Hand : Cursors.Cross;
            Invalidate();
        }
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (_dragIndex >= 0)
        {
            _dragIndex = -1;
            Capture = false;
            PointsChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        if (_hoverIndex != -1)
        {
            _hoverIndex = -1;
            Invalidate();
        }
    }

    protected override void OnDpiChangedAfterParent(EventArgs e)
    {
        base.OnDpiChangedAfterParent(e);
        Invalidate();
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        Invalidate();
    }

    private void AddPointAt(Point location)
    {
        double celsius = ClampTemp(TempOf(location.X));
        int rpm = ClampRpm(RpmOf(location.Y));

        // 避免与已有点过近
        foreach (PointF existing in _points)
        {
            if (Math.Abs(existing.X - celsius) < 1.5)
            {
                return;
            }
        }

        _points.Add(new PointF((float)celsius, rpm));
        _points.Sort((a, b) => a.X.CompareTo(b.X));
        _dragIndex = _points.FindIndex(p => Math.Abs(p.X - celsius) < 0.001);
        Capture = true;
        PointsChanged?.Invoke(this, EventArgs.Empty);
        Invalidate();
    }

    private void MovePoint(int index, Point location)
    {
        if (index < 0 || index >= _points.Count)
        {
            return;
        }

        double celsius = ClampTemp(TempOf(location.X));
        int rpm = ClampRpm(RpmOf(location.Y));

        double lower = index > 0 ? _points[index - 1].X + 0.5 : MinTemp;
        double upper = index < _points.Count - 1 ? _points[index + 1].X - 0.5 : MaxTemp;
        celsius = Math.Clamp(celsius, lower, upper);

        _points[index] = new PointF((float)celsius, rpm);
        PointsChanged?.Invoke(this, EventArgs.Empty);
        Invalidate();
    }

    private int HitTest(Point location)
    {
        float radius = LogicalToDeviceUnits(10);
        for (int i = 0; i < _points.Count; i++)
        {
            PointF screen = new(XOf(_points[i].X), YOf((int)_points[i].Y));
            if (Math.Abs(screen.X - location.X) <= radius && Math.Abs(screen.Y - location.Y) <= radius)
            {
                return i;
            }
        }

        return -1;
    }

    private void TickAnimation()
    {
        if (double.IsNaN(_liveCelsius))
        {
            _animation.Stop();
            return;
        }

        if (double.IsNaN(_animatedCelsius))
        {
            _animatedCelsius = _liveCelsius;
            _animatedRpm = _liveTarget;
        }

        double dt = 0.2;
        _animatedCelsius += (_liveCelsius - _animatedCelsius) * dt;
        _animatedRpm += (_liveTarget - _animatedRpm) * dt;

        bool settled = Math.Abs(_liveCelsius - _animatedCelsius) < 0.1
            && Math.Abs(_liveTarget - _animatedRpm) < 1.5;

        if (settled)
        {
            _animatedCelsius = _liveCelsius;
            _animatedRpm = _liveTarget;
            _animation.Stop();
        }

        Invalidate();
    }

    private static double ClampTemp(double value) => Math.Clamp(value, MinTemp, MaxTemp);

    private static int ClampRpm(int value) => Math.Clamp(value, MinRpm, MaxRpm);
}
