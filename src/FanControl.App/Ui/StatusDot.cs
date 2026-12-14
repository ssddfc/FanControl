using System.ComponentModel;

namespace FanControl.App.Ui;

/// <summary>状态栏前的圆点：颜色表示引擎状态。</summary>
internal sealed class StatusDot : Control
{
    private Color _dotColor = AppTheme.Neutral;

    public StatusDot()
    {
        SetStyle(
            ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
            ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
            ControlStyles.SupportsTransparentBackColor, true);
        BackColor = Color.Transparent;
        Size = new Size(10, 10);
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color DotColor
    {
        get => _dotColor;
        set
        {
            if (_dotColor != value)
            {
                _dotColor = value;
                Invalidate();
            }
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.Clear(AppTheme.ParentBackground(this));
        e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        float scale = DeviceDpi / 96f;
        float diameter = 8f * scale;
        float x = (Width - diameter) / 2f;
        float y = (Height - diameter) / 2f;
        using SolidBrush brush = new(_dotColor);
        e.Graphics.FillEllipse(brush, x, y, diameter, diameter);
    }
}
