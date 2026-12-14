using FanControl.Abstractions;

namespace FanControl.App.Ui;

/// <summary>统一配色与控件样式：Windows 11 设置式浅色卡片 + macOS 式留白与层级。</summary>
internal static class AppTheme
{
    public static readonly Color Window = Color.FromArgb(243, 244, 247);
    public static readonly Color Surface = Color.White;
    public static readonly Color Border = Color.FromArgb(226, 229, 235);
    public static readonly Color Text = Color.FromArgb(28, 30, 36);
    public static readonly Color TextSecondary = Color.FromArgb(102, 108, 120);
    public static readonly Color TextTertiary = Color.FromArgb(150, 156, 168);
    public static readonly Color Accent = Color.FromArgb(0, 110, 220);
    public static readonly Color AccentHover = Color.FromArgb(0, 96, 196);
    public static readonly Color AccentDown = Color.FromArgb(0, 84, 172);
    public static readonly Color Control = Color.FromArgb(247, 248, 251);
    public static readonly Color ControlBorder = Color.FromArgb(214, 218, 226);
    public static readonly Color Hover = Color.FromArgb(238, 241, 245);
    public static readonly Color Down = Color.FromArgb(226, 231, 238);
    public static readonly Color Good = Color.FromArgb(24, 150, 82);
    public static readonly Color Warn = Color.FromArgb(214, 122, 20);
    public static readonly Color Bad = Color.FromArgb(196, 62, 50);
    public static readonly Color Neutral = Color.FromArgb(152, 158, 170);

    public const string FontFamily = "Microsoft YaHei UI";

    public static Font TitleFont() => new(FontFamily, 17F, FontStyle.Bold);

    public static Font SectionFont() => new(FontFamily, 11F, FontStyle.Bold);

    public static Font BodyFont() => new(FontFamily, 9F);

    public static Font SmallFont() => new(FontFamily, 8.25F);

    /// <summary>扁平按钮：primary = 强调色实心，否则白底细边框。</summary>
    public static void StyleButton(Button button, bool primary = false)
    {
        button.FlatStyle = FlatStyle.Flat;
        button.FlatAppearance.BorderSize = primary ? 0 : 1;
        button.FlatAppearance.BorderColor = ControlBorder;
        button.FlatAppearance.MouseOverBackColor = primary ? AccentHover : Hover;
        button.FlatAppearance.MouseDownBackColor = primary ? AccentDown : Down;
        button.BackColor = primary ? Accent : Surface;
        button.ForeColor = primary ? Color.White : Text;
        button.Font = BodyFont();
        button.Cursor = Cursors.Hand;
        button.UseVisualStyleBackColor = false;
    }

    public static Color StateColor(EngineState state) => state switch
    {
        EngineState.Monitoring => Good,
        EngineState.Degraded => Warn,
        EngineState.SafeMode => Bad,
        _ => Neutral,
    };

    /// <summary>自绘控件需要先铺实所在容器的底色，避免透明背景留下旧画面/黑块。</summary>
    public static Color ParentBackground(Control control)
    {
        for (Control? parent = control.Parent; parent is not null; parent = parent.Parent)
        {
            Color color = parent.BackColor;
            if (color.A == 255)
            {
                return color;
            }
        }

        return Window;
    }
}
