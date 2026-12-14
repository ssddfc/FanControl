using System.ComponentModel;
using System.Drawing.Drawing2D;

namespace FanControl.App.Ui;

/// <summary>
/// 悬浮圆角卡片：白色表面 + 柔和的环境投影与贴边阴影；鼠标悬停时轻微放大、投影加深（动画）。
/// 投影画在控件自身留白里，内容 Padding 会自动叠加投影留白（用 SetPadding 设置逻辑内边距）。
/// </summary>
internal sealed class CardPanel : Panel
{
    private const int BaseRadius = 18;
    private const int ShadowBase = 10;
    private const float HoverGrow = 3.5f;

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

        // 悬停时卡片表面轻微放大并上移，投影同步加深。
        float grow = _elevation * HoverGrow * scale;
        surface.Inflate(grow, grow);
        surface.Offset(0, -_elevation * 1.6f * scale);

        // 环境投影：径向渐变从卡片中心向外衰减，边缘自然消失。
        RectangleF ambient = RectangleF.Inflate(surface, 12f * scale + grow * 0.6f, 10f * scale + grow * 0.5f);
        ambient.Offset(0, 8f * scale + _elevation * 3.5f * scale);
        using (GraphicsPath ambientPath = RoundedRect(ambient, radius + 9f * scale))
        using (PathGradientBrush ambientBrush = new(ambientPath))
        {
            ambientBrush.CenterPoint = new PointF(
                surface.Left + surface.Width / 2f,
                surface.Top + surface.Height / 2f + 2f * scale);
            ambientBrush.CenterColor = Color.FromArgb((int)Math.Round(46 + _elevation * 26), 0, 0, 0);
            ambientBrush.SurroundColors = new[] { Color.FromArgb(0, 0, 0, 0) };
            g.FillPath(ambientBrush, ambientPath);
        }

        // 贴边阴影：让卡片与背景之间有清晰但很淡的接地感。
        RectangleF contact = RectangleF.Inflate(surface, 2f * scale, 2f * scale);
        contact.Offset(0, 2f * scale + _elevation * 1.5f * scale);
        using (GraphicsPath contactPath = RoundedRect(contact, radius + 2f * scale))
        using (SolidBrush contactBrush = new(Color.FromArgb((int)Math.Round(16 + _elevation * 10), 0, 0, 0)))
        {
            g.FillPath(contactBrush, contactPath);
        }

        // 卡片表面：顶部白、底部极淡灰，形成轻微的"浮起"质感。
        using (GraphicsPath surfacePath = RoundedRect(surface, radius))
        {
            using (LinearGradientBrush brush = new(
                       new PointF(surface.Left, surface.Top),
                       new PointF(surface.Left, surface.Bottom + 1f),
                       Color.White,
                       AppTheme.SurfaceSoft))
            {
                g.FillPath(brush, surfacePath);
            }

            using Pen border = new(
                _elevation > 0.5f ? Color.FromArgb(225, 228, 235) : AppTheme.Border,
                Math.Max(1f, scale));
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
