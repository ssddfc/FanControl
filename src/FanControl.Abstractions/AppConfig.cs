namespace FanControl.Abstractions;

/// <summary>曲线点（配置层）。</summary>
public sealed record FanCurvePointConfig(double Celsius, int Rpm);

/// <summary>一个风扇方案：id + 名称 + 曲线。</summary>
public sealed record FanProfileConfig(string Id, string Name, List<FanCurvePointConfig> Curve);

/// <summary>控制参数（默认值来自实机标定：峰值 7163/6933、下届 1000、限速 800、死区 150）。</summary>
public sealed record ControlSettingsConfig
{
    public int TickMs { get; init; } = 1000;

    public int MinRpm { get; init; } = 1000;

    public int MaxRpmFan0 { get; init; } = 7163;

    public int MaxRpmFan1 { get; init; } = 6933;

    public int RampRpmPerSecond { get; init; } = 800;

    public int DeadbandRpm { get; init; } = 150;
}

/// <summary>应用配置，JSON 持久化到 %APPDATA%\FanControl\config.json。</summary>
public sealed record AppConfig
{
    public int SchemaVersion { get; init; } = 1;

    public string ActiveProfile { get; init; } = "balanced";

    public List<FanProfileConfig> Profiles { get; init; } = new();

    public ControlSettingsConfig Control { get; init; } = new();

    public static AppConfig CreateDefault() => new()
    {
        Profiles = new List<FanProfileConfig>
        {
            new("balanced", "平衡", new List<FanCurvePointConfig>
            {
                new(40, 1500),
                new(55, 3000),
                new(70, 5500),
                new(85, 7000),
                new(100, 7163),
            }),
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
