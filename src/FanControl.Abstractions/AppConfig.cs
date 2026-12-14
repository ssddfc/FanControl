using FanControl.Domain;

namespace FanControl.Abstractions;

/// <summary>方案类型常量；对应 config.json 里每个方案的 kind 字段。</summary>
public static class ProfileKinds
{
    /// <summary>温度曲线方案（默认值，兼容没有 kind 字段的旧配置）。</summary>
    public const string Curve = "curve";

    /// <summary>固定转速方案：忽略温度，始终输出 fixedRpm。</summary>
    public const string Fixed = "fixed";

    public static bool IsKnown(string? kind) => kind is Curve or Fixed;
}

/// <summary>曲线点（配置层）。</summary>
public sealed record FanCurvePointConfig(double Celsius, int Rpm);

/// <summary>一个风扇方案：id + 名称 + 类型；曲线方案用 Curve，固定转速方案用 FixedRpm。</summary>
public sealed record FanProfileConfig(string Id, string Name, List<FanCurvePointConfig> Curve)
{
    /// <summary>curve 或 fixed；缺省 curve，保证旧配置（无该字段）可直接加载。</summary>
    public string Kind { get; init; } = ProfileKinds.Curve;

    /// <summary>kind = fixed 时的目标转速（RPM）；曲线方案为 null。</summary>
    public int? FixedRpm { get; init; }
}

/// <summary>控制参数（默认值来自实机标定：峰值 7163/6933、下界 1000、限速 800、死区 150）。</summary>
public sealed record ControlSettingsConfig
{
    public int TickMs { get; init; } = 1000;

    public int MinRpm { get; init; } = 1000;

    public int MaxRpmFan0 { get; init; } = 7163;

    public int MaxRpmFan1 { get; init; } = 6933;

    public int RampRpmPerSecond { get; init; } = 800;

    public int DeadbandRpm { get; init; } = 150;
}

/// <summary>PL 锁定设置：Locked 时看门狗每 10 s 检查 MSR 0x610，把漂移写回这些值。</summary>
public sealed record PowerLimitSettingsConfig
{
    public double Pl1Watts { get; init; } = 30;

    public double Pl2Watts { get; init; } = 38;

    public int DurationSeconds { get; init; } = 8;

    /// <summary>是否启用漂移看门狗；关闭时只保留数值，不写硬件。</summary>
    public bool Locked { get; init; }

    public PowerLimit ToPowerLimit() => new(Pl1Watts, Pl2Watts, DurationSeconds);
}

/// <summary>电池充电上限设置：Enabled 时把停止充电阈值设为 LimitPercent（80–100%，100=不限制）。</summary>
public sealed record BatteryChargeSettingsConfig
{
    public bool Enabled { get; init; }

    public int LimitPercent { get; init; } = 80;
}

/// <summary>应用配置，JSON 持久化到 %APPDATA%\FanControl\config.json。</summary>
public sealed record AppConfig
{
    public int SchemaVersion { get; init; } = 1;

    public string ActiveProfile { get; init; } = "balanced";

    public List<FanProfileConfig> Profiles { get; init; } = new();

    public ControlSettingsConfig Control { get; init; } = new();

    /// <summary>PL 设定与锁定状态；旧配置没有该字段时默认为未锁定。</summary>
    public PowerLimitSettingsConfig PowerLimit { get; init; } = new();

    /// <summary>电池充电上限；旧配置没有该字段时默认为关闭。</summary>
    public BatteryChargeSettingsConfig BatteryCharge { get; init; } = new();

    /// <summary>新建曲线方案的默认点（与内置“平衡”一致）。</summary>
    public static List<FanCurvePointConfig> CreateDefaultCurve() => new()
    {
        new(40, 1500),
        new(55, 3000),
        new(70, 5500),
        new(85, 7000),
        new(100, 7163),
    };

    public static AppConfig CreateDefault() => new()
    {
        Profiles = new List<FanProfileConfig>
        {
            new("balanced", "平衡", CreateDefaultCurve()),
            new("quiet", "静音", new List<FanCurvePointConfig>
            {
                new(40, 1000),
                new(55, 2000),
                new(70, 4200),
                new(85, 6000),
                new(100, 7000),
            }),
        },
    };
}
