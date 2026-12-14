using System.Drawing.Drawing2D;

namespace FanControl.App.Ui;

/// <summary>扁平圆角卡片：白底 + 细边框，无投影、无悬停动画；内容 Padding 用 SetPadding(逻辑像素) 设置。</summary>
internal sealed class CardPanel : Panel
{
    private const int BaseRadius = 18;
    private int _logicalPadding = 16;

    public CardPanel()
    {
        DoubleBuffered = true;
        BackColor = AppTheme.Window;
    }

    /// <summary>内容逻辑内边距。</summary>
    public void SetPadding(int logicalPadding)
    {
        _logicalPadding = logicalPadding;
        ApplyPadding();
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        ApplyPadding();
    }

    protected override void OnDpiChangedAfterParent(EventArgs e)
    {
        base.OnDpiChangedAfterParent(e);
        ApplyPadding();
        Invalidate();
    }

    private void ApplyPadding()
    {
        Padding = new Padding(LogicalToDeviceUnits(_logicalPadding));
    }

    protected override void OnPaintBackground(PaintEventArgs pevent)
    {
        // 背景与圆角表面一起在 OnPaint 里画
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;

        using (SolidBrush background = new(BackColor))
        {
            g.FillRectangle(background, ClientRectangle);
        }

        float scale = DeviceDpi / 96f;
        RectangleF surface = new(0, 0, Math.Max(2, Width - 1), Math.Max(2, Height - 1));
        float radius = BaseRadius * scale;
        using GraphicsPath surfacePath = RoundedRect(surface, radius);
        using (SolidBrush surfaceBrush = new(AppTheme.Surface))
        {
            g.FillPath(surfaceBrush, surfacePath);
        }

        using Pen border = new(AppTheme.Border, Math.Max(1f, scale));
        g.DrawPath(border, surfacePath);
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
