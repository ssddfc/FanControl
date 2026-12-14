using System.ComponentModel;
using System.Drawing.Drawing2D;

namespace FanControl.App.Ui;

/// <summary>
/// 悬浮圆角卡片：白色渐变表面 + 多层柔和投影；鼠标悬停时投影加深（抬升感，带动画）。
/// 投影画在控件自身留白里，内容 Padding 会自动叠加投影留白（用 SetPadding 设置逻辑内边距）。
/// </summary>
internal sealed class CardPanel : Panel
{
    private const int BaseRadius = 18;
    private const int ShadowBase = 7;
    private const int ShadowLayers = 6;

    private readonly System.Windows.Forms.Timer _hoverTimer;
    private readonly System.Windows.Forms.Timer _animationTimer;
    private int _logicalPadding = 16;
    private bool _hover;
    private float _elevation;
    private float _elevationTarget;

    public CardPanel()
    {
        DoubleBuffered = true;
        BackColor = AppTheme.Window;
        _hoverTimer = new System.Windows.Forms.Timer { Interval = 90 };
        _hoverTimer.Tick += (_, _) => PollHover();
        _animationTimer = new System.Windows.Forms.Timer { Interval = 16 };
        _animationTimer.Tick += (_, _) => TickAnimation();
    }

    /// <summary>内容逻辑内边距；投影留白会自动加上。</summary>
    public void SetPadding(int logicalPadding)
    {
        _logicalPadding = logicalPadding;
        ApplyPadding();
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        ApplyPadding();
        _hoverTimer.Start();
    }

    protected override void OnHandleDestroyed(EventArgs e)
    {
        _hoverTimer.Stop();
        base.OnHandleDestroyed(e);
    }

    protected override void OnDpiChangedAfterParent(EventArgs e)
    {
        base.OnDpiChangedAfterParent(e);
        ApplyPadding();
        Invalidate();
    }

    private int ShadowSize => LogicalToDeviceUnits(ShadowBase);

    private void ApplyPadding()
    {
        int shadow = ShadowSize;
        int content = LogicalToDeviceUnits(_logicalPadding);
        Padding = new Padding(content + shadow);
    }

    private void PollHover()
    {
        if (!IsHandleCreated)
        {
            return;
        }

        bool hover = ClientRectangle.Contains(PointToClient(Cursor.Position)) && Visible && Enabled;
        if (hover == _hover)
        {
            return;
        }

        _hover = hover;
        _elevationTarget = hover ? 1f : 0f;
        if (!_animationTimer.Enabled)
        {
            _animationTimer.Start();
        }
    }

    private void TickAnimation()
    {
        float delta = _elevationTarget - _elevation;
        if (Math.Abs(delta) < 0.02f)
        {
            _elevation = _elevationTarget;
            _animationTimer.Stop();
        }
        else
        {
            _elevation += delta * 0.2f;
        }

        Invalidate();
    }

    protected override void OnPaintBackground(PaintEventArgs pevent)
    {
        // 背景与投影一起在 OnPaint 里画
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;

        using (SolidBrush bg = new(BackColor))
        {
            g.FillRectangle(bg, ClientRectangle);
        }

        float scale = DeviceDpi / 96f;
        int shadow = (int)Math.Round(ShadowBase * scale);
        RectangleF surface = new(shadow, shadow, Math.Max(2, Width - shadow * 2), Math.Max(2, Height - shadow * 2));
        float radius = BaseRadius * scale;

        // 多层半透明圆角矩形叠加出柔和投影；悬停时投影更深、更远。
        for (int i = ShadowLayers; i >= 1; i--)
        {
            float grow = i * 1.15f * scale + _elevation * 1.2f * scale;
            float offsetY = (2.2f + _elevation * 2.6f) * scale;
            RectangleF layer = RectangleF.Inflate(surface, grow, grow * 0.85f);
            layer.Offset(0, offsetY);
            int alpha = (int)Math.Round(5 + _elevation * 4);
            using GraphicsPath path = RoundedRect(layer, radius + grow * 0.6f);
            using SolidBrush brush = new(Color.FromArgb(alpha, 0, 0, 0));
            g.FillPath(brush, path);
        }

        // 卡片表面：极淡的上下渐变，提升"纸质/玻璃"层次。
        using (GraphicsPath surfacePath = RoundedRect(surface, radius))
        using (LinearGradientBrush brush = new(
                   new PointF(surface.Left, surface.Top),
                   new PointF(surface.Left, surface.Bottom),
                   Color.White,
                   _elevation > 0.01f ? Color.White : AppTheme.SurfaceSoft))
        {
            g.FillPath(brush, surfacePath);
            using Pen border = new(AppTheme.Border, Math.Max(1f, scale));
            g.DrawPath(border, surfacePath);
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _hoverTimer.Dispose();
            _animationTimer.Dispose();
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
