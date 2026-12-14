using FanControl.Abstractions;

namespace FanControl.App.Ui;

/// <summary>统一配色与控件样式：Apple Store 式浅色悬浮卡片（白卡、柔和投影、大圆角、强调蓝）。</summary>
internal static class AppTheme
{
    public static readonly Color Window = Color.FromArgb(245, 245, 247);
    public static readonly Color Surface = Color.White;
    public static readonly Color SurfaceSoft = Color.FromArgb(251, 251, 253);
    public static readonly Color Border = Color.FromArgb(232, 232, 237);
    public static readonly Color Text = Color.FromArgb(29, 29, 31);
    public static readonly Color TextSecondary = Color.FromArgb(110, 110, 115);
    public static readonly Color TextTertiary = Color.FromArgb(152, 152, 158);
    public static readonly Color Accent = Color.FromArgb(0, 113, 227);
    public static readonly Color AccentHover = Color.FromArgb(0, 125, 237);
    public static readonly Color AccentDown = Color.FromArgb(0, 96, 196);
    public static readonly Color Control = Color.FromArgb(247, 247, 249);
    public static readonly Color ControlBorder = Color.FromArgb(217, 217, 222);
    public static readonly Color Hover = Color.FromArgb(242, 242, 245);
    public static readonly Color Down = Color.FromArgb(230, 230, 235);
    public static readonly Color Good = Color.FromArgb(52, 199, 89);
    public static readonly Color Warn = Color.FromArgb(255, 159, 10);
    public static readonly Color Bad = Color.FromArgb(255, 59, 48);
    public static readonly Color Neutral = Color.FromArgb(142, 142, 147);

    public const string FontFamily = "Microsoft YaHei UI";

    public static Font TitleFont() => new(FontFamily, 19F, FontStyle.Bold);

    public static Font SectionFont() => new(FontFamily, 11.5F, FontStyle.Bold);

    public static Font BodyFont() => new(FontFamily, 9F);

    public static Font SmallFont() => new(FontFamily, 8.25F);

    public static Color StateColor(EngineState state) => state switch
    {
        EngineState.Monitoring => Good,
        EngineState.Degraded => Warn,
        EngineState.SafeMode => Bad,
        _ => Neutral,
    };
}
