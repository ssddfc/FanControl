using System.Diagnostics;
using System.Text.Encodings.Web;
using System.Text.Json;
using FanControl.Abstractions;
using FanControl.Domain;
using FanControl.Drivers.Logging;

namespace FanControl.Drivers.Config;

/// <summary>加载结果：始终返回可用配置；Warning 非空表示发生过回退或建档。</summary>
public sealed record ConfigLoadResult(AppConfig Config, AppError? Warning);

/// <summary>
/// JSON 配置存储。规则：
/// 文件不存在 → 写默认配置；
/// 文件损坏/非法 → 备份为 *.broken-时间戳，回退默认并给出警告；
/// 保存用临时文件 + 原子替换。
/// </summary>
public sealed class JsonConfigStore
{
    private static readonly JsonSerializerOptions ReadOptions = new()
    {
        TypeInfoResolver = AppConfigJsonContext.Default,
    };

    private static readonly JsonSerializerOptions WriteOptions = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        TypeInfoResolver = AppConfigJsonContext.Default,
    };

    private readonly string _path;

    public JsonConfigStore(string path) => _path = path;

    public static string DefaultPath => System.IO.Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "FanControl", "config.json");

    public string Path => _path;

    public ConfigLoadResult Load()
    {
        if (!File.Exists(_path))
        {
            AppConfig created = AppConfig.CreateDefault();
            Result<Unit> save = Save(created);
            return new ConfigLoadResult(created, save.IsOk ? null : save.Error);
        }

        try
        {
            Stopwatch watch = Stopwatch.StartNew();
            string json = File.ReadAllText(_path);
            long readMs = watch.ElapsedMilliseconds;
            AppConfig? config = JsonSerializer.Deserialize<AppConfig>(json, ReadOptions);
            long parseMs = watch.ElapsedMilliseconds;
            // 旧配置迁移：把全局 PL/电池设置复制给缺少这些字段的方案。
            config = config?.NormalizeProfiles();
            string? invalid = Validate(config);
            FileLog.Info("config", $"load read={readMs}ms parse={parseMs - readMs}ms validate={watch.ElapsedMilliseconds - parseMs}ms");
            if (invalid is not null)
            {
                return Fallback(ErrorCodes.Fc1003, "配置内容非法，已回退默认", invalid);
            }

            return new ConfigLoadResult(config!, null);
        }
        catch (Exception ex)
        {
            return Fallback(ErrorCodes.Fc1002, "配置文件损坏，已备份并回退默认", ex.Message);
        }
    }

    public Result<Unit> Save(AppConfig config)
    {
        try
        {
            string? directory = System.IO.Path.GetDirectoryName(_path);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            string temp = _path + ".tmp";
            File.WriteAllText(temp, JsonSerializer.Serialize(config, WriteOptions));
            File.Move(temp, _path, true);
            return Result<Unit>.Ok(Unit.Value);
        }
        catch (Exception ex)
        {
            return Result<Unit>.Fail(new AppError(ErrorCodes.Fc1004, ErrorSeverity.Fault, "保存配置失败", ex.Message));
        }
    }

    private ConfigLoadResult Fallback(string code, string message, string detail)
    {
        Backup();
        AppConfig fallback = AppConfig.CreateDefault();
        Save(fallback);
        return new ConfigLoadResult(fallback, new AppError(code, ErrorSeverity.Warning, message, detail));
    }

    private void Backup()
    {
        try
        {
            if (File.Exists(_path))
            {
                File.Copy(_path, $"{_path}.broken-{DateTime.Now:yyyyMMdd-HHmmss}", true);
            }
        }
        catch
        {
            // 备份失败不应阻塞回退
        }
    }

    private static string? Validate(AppConfig? config)
    {
        if (config is null)
        {
            return "反序列化结果为空";
        }

        if (config.SchemaVersion != 1)
        {
            return $"不支持的 schemaVersion：{config.SchemaVersion}";
        }

        if (config.Profiles is null || config.Profiles.Count == 0)
        {
            return "没有任何风扇配置";
        }

        foreach (FanProfileConfig profile in config.Profiles)
        {
            if (string.IsNullOrWhiteSpace(profile.Id))
            {
                return "存在空 id 的配置";
            }

            if (!ProfileKinds.IsKnown(profile.Kind))
            {
                return $"{profile.Id}: 未知方案类型 {profile.Kind}";
            }

            PowerLimitSettingsConfig? profilePower = profile.PowerLimit;
            if (profilePower is null)
            {
                return $"{profile.Id}: 缺少方案功耗墙设置";
            }

            if (profilePower.Locked && !PowerLimitRules.TryValidate(profilePower.ToPowerLimit(), out string? profilePowerError))
            {
                return $"{profile.Id}: powerLimit: " + profilePowerError;
            }

            BatteryChargeSettingsConfig? profileBattery = profile.BatteryCharge;
            if (profileBattery is null)
            {
                return $"{profile.Id}: 缺少方案电池设置";
            }

            if (profileBattery.Enabled && !BatteryChargeRules.TryValidate(profileBattery.LimitPercent, out string? profileBatteryError))
            {
                return $"{profile.Id}: batteryCharge: " + profileBatteryError;
            }

            if (profile.Kind == ProfileKinds.Fixed)
            {
                if (profile.FixedRpm is not { } rpm)
                {
                    return $"{profile.Id}: 固定转速方案缺少 fixedRpm";
                }

                if (!ProfileEditor.TryValidateFixedRpm(rpm, out string? rpmError))
                {
                    return $"{profile.Id}: {rpmError}";
                }

                continue;
            }

            bool ok = FanCurve.TryCreate(
                profile.Curve.Select(p => new FanCurvePoint(p.Celsius, p.Rpm)),
                out _,
                out string? curveError);

            if (!ok)
            {
                return $"{profile.Id}: {curveError}";
            }
        }

        if (config.Profiles.All(p => p.Id != config.ActiveProfile))
        {
            return $"activeProfile 不存在：{config.ActiveProfile}";
        }

        PowerLimitSettingsConfig power = config.PowerLimit;
        if (power is null)
        {
            return "powerLimit 不能为 null";
        }

        if (power.Locked && !PowerLimitRules.TryValidate(power.ToPowerLimit(), out string? powerError))
        {
            return "powerLimit: " + powerError;
        }

        return ValidateBattery(config.BatteryCharge);
    }

    private static string? ValidateBattery(BatteryChargeSettingsConfig? battery)
    {
        if (battery is null)
        {
            return "batteryCharge 不能为 null";
        }

        if (battery.Enabled && !BatteryChargeRules.TryValidate(battery.LimitPercent, out string? error))
        {
            return "batteryCharge: " + error;
        }

        return null;
    }
}
