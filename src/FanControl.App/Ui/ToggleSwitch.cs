using System.Drawing.Drawing2D;

namespace FanControl.App.Ui;

/// <summary>
/// Windows 11 风格开关（只画开关本体；说明文字由旁边的 Label 负责，避免自定义绘制里处理文字度量）。
/// 保留 CheckBox 语义：Checked / CheckedChanged / 键盘空格。
/// </summary>
internal sealed class ToggleSwitch : CheckBox
{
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
    }

    protected override void OnCheckedChanged(EventArgs e)
    {
        base.OnCheckedChanged(e);
        Invalidate();
    }

    protected override void OnEnabledChanged(EventArgs e)
    {
        base.OnEnabledChanged(e);
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs pevent)
    {
        Graphics g = pevent.Graphics;
        g.Clear(AppTheme.ParentBackground(this));
        g.SmoothingMode = SmoothingMode.AntiAlias;

        int height = Math.Max(8, Height);
        int width = Math.Max(16, Width);
        int diameter = height - 1;

        Color trackColor = !Enabled
            ? Color.FromArgb(230, 232, 238)
            : Checked ? AppTheme.Accent : Color.FromArgb(198, 203, 212);
        using (SolidBrush brush = new(trackColor))
        {
            // 胶囊形轨道用「两个圆 + 中间矩形」拼出来，避免 GraphicsPath 圆弧在部分 DPI 下出现底部多画的伪影。
            g.FillEllipse(brush, 0, 0, diameter, diameter);
            g.FillEllipse(brush, width - height, 0, diameter, diameter);
            g.FillRectangle(brush, height / 2, 0, Math.Max(1, width - height), diameter);
        }

        int knob = Math.Max(4, height - 4);
        int knobX = Checked ? width - knob - 2 : 2;
        int knobY = 2;
        using SolidBrush knobBrush = new(Color.White);
        g.FillEllipse(knobBrush, knobX, knobY, knob, knob);
    }
}
