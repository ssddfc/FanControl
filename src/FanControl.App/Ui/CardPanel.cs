using System.Drawing.Drawing2D;

namespace FanControl.App.Ui;

/// <summary>圆角白色卡片；用 Region 裁剪，不做阴影以保证性能。</summary>
internal sealed class CardPanel : Panel
{
    public CardPanel()
    {
        DoubleBuffered = true;
        BackColor = Color.White;
        Padding = new Padding(18);
    }

    private const int CornerRadius = 12;

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        UpdateRegion();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using GraphicsPath path = RoundRect(ClientRectangle, CornerRadius);
        using Pen pen = new(Color.FromArgb(228, 229, 235));
        e.Graphics.DrawPath(pen, path);
    }

    private void UpdateRegion()
    {
        if (Width <= 0 || Height <= 0)
        {
            return;
        }

        using GraphicsPath path = RoundRect(new Rectangle(0, 0, Width, Height), CornerRadius);
        Region?.Dispose();
        Region = new Region(path);
    }

    private static GraphicsPath RoundRect(Rectangle rect, int radius)
    {
        GraphicsPath path = new();
        int d = Math.Max(2, radius * 2);
        Rectangle r = new(rect.X, rect.Y, Math.Max(2, rect.Width - 1), Math.Max(2, rect.Height - 1));
        path.AddArc(r.Left, r.Top, d, d, 180, 90);
        path.AddArc(r.Right - d, r.Top, d, d, 270, 90);
        path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        path.AddArc(r.Left, r.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }
}
