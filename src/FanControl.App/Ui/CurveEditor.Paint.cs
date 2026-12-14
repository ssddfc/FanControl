using System.Drawing.Drawing2D;
using System.Drawing.Text;

namespace FanControl.App.Ui;

internal sealed partial class CurveEditor
{
    private readonly Pen _gridPen = new(Color.FromArgb(242, 242, 247), 1f);
    private readonly Pen _axisPen = new(Color.FromArgb(210, 210, 215), 1f);
    private readonly Pen _curvePen = new(Color.FromArgb(0, 113, 227), 2.4f);
    private readonly Pen _wallPen = new(Color.FromArgb(255, 149, 0), 1.3f) { DashStyle = DashStyle.Dash };
    private readonly Pen _livePen = new(Color.FromArgb(130, 0, 113, 227), 1.2f) { DashStyle = DashStyle.Dot };
    private readonly Pen _haloPen = new(Color.FromArgb(55, 0, 113, 227), 5f);
    private readonly SolidBrush _pointFill = new(Color.FromArgb(0, 113, 227));
    private readonly SolidBrush _white = new(Color.White);
    private readonly SolidBrush _tipBack = new(Color.FromArgb(246, 248, 252));
    private readonly Pen _tipBorder = new(Color.FromArgb(220, 224, 232), 1f);
    private readonly Font _axisFont = new("Microsoft YaHei UI", 7.5f);
    private readonly Font _tipFont = new("Microsoft YaHei UI", 8.5f);
    private readonly SolidBrush _textBrush = new(Color.FromArgb(110, 110, 115));

    private RectangleF PlotRect
    {
        get
        {
            int left = LogicalToDeviceUnits(54);
            int right = LogicalToDeviceUnits(16);
            int top = LogicalToDeviceUnits(18);
            int bottom = LogicalToDeviceUnits(34);
            return new RectangleF(left, top, Math.Max(20, Width - left - right), Math.Max(20, Height - top - bottom));
        }
    }

    private float XOf(double celsius) =>
        (float)(PlotRect.Left + ((celsius - MinTemp) / (MaxTemp - MinTemp) * PlotRect.Width));

    private float YOf(int rpm) =>
        (float)(PlotRect.Bottom - ((rpm - MinRpm) / (double)(MaxRpm - MinRpm) * PlotRect.Height));

    private double TempOf(float x) => MinTemp + ((x - PlotRect.Left) / PlotRect.Width * (MaxTemp - MinTemp));

    private int RpmOf(float y) => (int)Math.Round(MinRpm + ((PlotRect.Bottom - y) / PlotRect.Height * (MaxRpm - MinRpm)));

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

        DrawGrid(g);
        DrawWall(g);
        DrawCurve(g);
        DrawPoints(g);
        DrawLive(g);
        DrawTooltip(g);
    }

    private void DrawGrid(Graphics g)
    {
        RectangleF plot = PlotRect;

        for (int rpm = 1000; rpm <= 7000; rpm += 1000)
        {
            float y = YOf(rpm);
            g.DrawLine(_gridPen, plot.Left, y, plot.Right, y);
            TextRenderer.DrawText(g, rpm.ToString(), _axisFont,
                new Point((int)plot.Left - LogicalToDeviceUnits(46), (int)y - LogicalToDeviceUnits(7)),
                Color.FromArgb(152, 152, 158));
        }

        for (int celsius = 30; celsius <= 100; celsius += 10)
        {
            float x = XOf(celsius);
            g.DrawLine(_gridPen, x, plot.Top, x, plot.Bottom);
            TextRenderer.DrawText(g, celsius.ToString(), _axisFont,
                new Point((int)x - LogicalToDeviceUnits(8), (int)plot.Bottom + LogicalToDeviceUnits(6)),
                Color.FromArgb(152, 152, 158));
        }

        g.DrawLine(_axisPen, plot.Left, plot.Bottom, plot.Right, plot.Bottom);
        g.DrawLine(_axisPen, plot.Left, plot.Top, plot.Left, plot.Bottom);

        TextRenderer.DrawText(g, "温度 °C", _axisFont,
            new Point((int)plot.Right - LogicalToDeviceUnits(46), (int)plot.Bottom + LogicalToDeviceUnits(16)),
            _textBrush.Color);
        TextRenderer.DrawText(g, "RPM", _axisFont,
            new Point((int)plot.Left - LogicalToDeviceUnits(48), (int)plot.Top - LogicalToDeviceUnits(16)),
            _textBrush.Color);
    }

    private void DrawWall(Graphics g)
    {
        float x = XOf(TempWall);
        g.DrawLine(_wallPen, x, PlotRect.Top, x, PlotRect.Bottom);

        // 标签放在图底部：曲线通常贴着顶部（85–100°C 接近峰值），放上面会压住工作点。
        TextRenderer.DrawText(g, "温度墙 90°C", _axisFont,
            new Point((int)x - LogicalToDeviceUnits(34), (int)PlotRect.Bottom - LogicalToDeviceUnits(18)),
            Color.FromArgb(200, 120, 10));
    }

    private void DrawCurve(Graphics g)
    {
        if (_points.Count == 0)
        {
            return;
        }

        PointF[] screen = _points.Select(p => new PointF(XOf(p.X), YOf((int)p.Y))).ToArray();
        if (screen.Length >= 2)
        {
            g.DrawLines(_curvePen, screen);
        }
    }

    private void DrawPoints(Graphics g)
    {
        float scale = DeviceDpi / 96f;
        float normal = 4.5f * scale;
        float hover = 6.5f * scale;

        for (int i = 0; i < _points.Count; i++)
        {
            PointF center = new(XOf(_points[i].X), YOf((int)_points[i].Y));
            float radius = i == _hoverIndex || i == _dragIndex ? hover : normal;

            if (i == _hoverIndex || i == _dragIndex)
            {
                g.DrawEllipse(_haloPen, center.X - radius - 2, center.Y - radius - 2, (radius + 2) * 2, (radius + 2) * 2);
            }

            g.FillEllipse(_white, center.X - radius, center.Y - radius, radius * 2, radius * 2);
            g.DrawEllipse(_curvePen, center.X - radius, center.Y - radius, radius * 2, radius * 2);
            g.FillEllipse(_pointFill, center.X - radius * 0.45f, center.Y - radius * 0.45f, radius * 0.9f, radius * 0.9f);
        }
    }

    private void DrawLive(Graphics g)
    {
        if (double.IsNaN(_animatedCelsius))
        {
            return;
        }

        float x = XOf(_animatedCelsius);
        g.DrawLine(_livePen, x, PlotRect.Top, x, PlotRect.Bottom);

        float y = YOf((int)Math.Round(_animatedRpm));
        float r = 5f * (DeviceDpi / 96f);
        g.DrawEllipse(_haloPen, x - r - 3, y - r - 3, (r + 3) * 2, (r + 3) * 2);
        g.FillEllipse(_liveBrushCache, x - r, y - r, r * 2, r * 2);
        g.DrawEllipse(_whitePen, x - r, y - r, r * 2, r * 2);
    }

    private void DrawTooltip(Graphics g)
    {
        if (_hoverIndex < 0 || _hoverIndex >= _points.Count || _dragIndex >= 0)
        {
            return;
        }

        PointF point = _points[_hoverIndex];
        string text = $"{point.X:0.0} °C  →  {(int)Math.Round(point.Y)} RPM";
        Size size = TextRenderer.MeasureText(text, _tipFont);

        int padding = LogicalToDeviceUnits(6);
        RectangleF box = new(
            XOf(point.X) + LogicalToDeviceUnits(10),
            YOf((int)point.Y) - size.Height - padding * 2 - LogicalToDeviceUnits(2),
            size.Width + padding * 2,
            size.Height + padding * 2);

        if (box.Right > ClientSize.Width - LogicalToDeviceUnits(4))
        {
            box.X = XOf(point.X) - box.Width - LogicalToDeviceUnits(10);
        }

        if (box.Top < LogicalToDeviceUnits(4))
        {
            box.Y = YOf((int)point.Y) + LogicalToDeviceUnits(10);
        }

        using GraphicsPath path = RoundedRect(box, LogicalToDeviceUnits(6));
        g.FillPath(_tipBack, path);
        g.DrawPath(_tipBorder, path);
        TextRenderer.DrawText(g, text, _tipFont,
            new Point((int)(box.Left + padding), (int)(box.Top + padding)),
            Color.FromArgb(40, 40, 48));
    }

    private static GraphicsPath RoundedRect(RectangleF rect, float radius)
    {
        GraphicsPath path = new();
        float d = radius * 2;
        path.AddArc(rect.Left, rect.Top, d, d, 180, 90);
        path.AddArc(rect.Right - d, rect.Top, d, d, 270, 90);
        path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
        path.AddArc(rect.Left, rect.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    private void DisposeResources()
    {
        _gridPen.Dispose();
        _axisPen.Dispose();
        _curvePen.Dispose();
        _wallPen.Dispose();
        _livePen.Dispose();
        _haloPen.Dispose();
        _pointFill.Dispose();
        _white.Dispose();
        _tipBack.Dispose();
        _tipBorder.Dispose();
        _axisFont.Dispose();
        _tipFont.Dispose();
        _textBrush.Dispose();
    }

    private readonly SolidBrush _liveBrushCache = new(Color.FromArgb(0, 113, 227));
    private readonly Pen _whitePen = new(Color.White, 1.2f);
}
