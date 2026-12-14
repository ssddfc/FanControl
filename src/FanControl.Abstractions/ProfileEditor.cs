using FanControl.Domain;

namespace FanControl.Abstractions;

/// <summary>
/// 方案编辑的纯函数集合：只产出新的 AppConfig，不读写磁盘、不碰 UI。
/// 调用方负责保存并同步到运行时；错误码见 docs/OBSERVABILITY.md（FC-1001/1005/1006/1007）。
/// </summary>
public static class ProfileEditor
{
    public const int MaxNameLength = 24;

    /// <summary>
    /// 新建完整方案（风扇 + 功耗墙 + 电池）。成功时 newId 返回生成的 id；曲线方案复制默认曲线。
    /// power/battery 为空时沿用配置的全局设置。
    /// </summary>
    public static Result<AppConfig> Add(
        AppConfig config,
        string name,
        string kind,
        int? fixedRpm,
        out string newId,
        PowerLimitSettingsConfig? powerLimit = null,
        BatteryChargeSettingsConfig? batteryCharge = null)
    {
        newId = string.Empty;
        string trimmed = (name ?? string.Empty).Trim();

        AppError? nameError = NameError(config, trimmed, excludeId: null);
        if (nameError is not null)
        {
            return Result<AppConfig>.Fail(nameError);
        }

        if (!ProfileKinds.IsKnown(kind))
        {
            return Fail(Invalid($"未知方案类型：{kind}"));
        }

        int? rpm = null;
        if (kind == ProfileKinds.Fixed)
        {
            if (fixedRpm is not { } value)
            {
                return Fail(Invalid("固定转速方案需要 fixedRpm"));
            }

            if (!TryValidateFixedRpm(value, out string? rpmError))
            {
                return Fail(Invalid(rpmError!));
            }

            rpm = value;
        }

        PowerLimitSettingsConfig power = powerLimit ?? config.PowerLimit;
        BatteryChargeSettingsConfig battery = batteryCharge ?? config.BatteryCharge;
        AppError? settingError = PowerError(power) ?? BatteryError(battery);
        if (settingError is not null)
        {
            return Fail(settingError);
        }

        List<FanCurvePointConfig> curve = kind == ProfileKinds.Fixed
            ? new List<FanCurvePointConfig>()
            : AppConfig.CreateDefaultCurve();

        string id = NewId(config, kind);
        FanProfileConfig created = new(id, trimmed, curve)
        {
            Kind = kind,
            FixedRpm = rpm,
            PowerLimit = power,
            BatteryCharge = battery,
        };
        List<FanProfileConfig> profiles = new(config.Profiles) { created };
        newId = id;
        return Result<AppConfig>.Ok(config with { Profiles = profiles });
    }

    /// <summary>
    /// 更新一个方案的全部内容：名称、风扇类型/固定转速、功耗墙、电池充电上限。
    /// 曲线点仍由主窗口曲线编辑器维护：固定→曲线且无曲线点时补默认曲线，其余保留原曲线。
    /// </summary>
    public static Result<AppConfig> Update(
        AppConfig config,
        string id,
        string name,
        string kind,
        int? fixedRpm,
        PowerLimitSettingsConfig powerLimit,
        BatteryChargeSettingsConfig batteryCharge)
    {
        int index = config.Profiles.FindIndex(p => p.Id == id);
        if (index < 0)
        {
            return NotFound(id);
        }

        string trimmed = (name ?? string.Empty).Trim();
        AppError? nameError = NameError(config, trimmed, excludeId: id);
        if (nameError is not null)
        {
            return Fail(nameError);
        }

        if (!ProfileKinds.IsKnown(kind))
        {
            return Fail(Invalid($"未知方案类型：{kind}"));
        }

        int? rpm = null;
        if (kind == ProfileKinds.Fixed)
        {
            if (fixedRpm is not { } value)
            {
                return Fail(Invalid("固定转速方案需要 fixedRpm"));
            }

            if (!TryValidateFixedRpm(value, out string? rpmError))
            {
                return Fail(Invalid(rpmError!));
            }

            rpm = value;
        }

        AppError? settingError = PowerError(powerLimit) ?? BatteryError(batteryCharge);
        if (settingError is not null)
        {
            return Fail(settingError);
        }

        FanProfileConfig existing = config.Profiles[index];
        List<FanCurvePointConfig> curve = kind == ProfileKinds.Curve && existing.Curve.Count == 0
            ? AppConfig.CreateDefaultCurve()
            : existing.Curve;
        List<FanProfileConfig> profiles = new(config.Profiles);
        profiles[index] = existing with
        {
            Name = trimmed,
            Kind = kind,
            FixedRpm = rpm,
            Curve = curve,
            PowerLimit = powerLimit,
            BatteryCharge = batteryCharge,
        };
        return Result<AppConfig>.Ok(config with { Profiles = profiles });
    }

    public static Result<AppConfig> Rename(AppConfig config, string id, string newName)
    {
        int index = config.Profiles.FindIndex(p => p.Id == id);
        if (index < 0)
        {
            return NotFound(id);
        }

        string trimmed = (newName ?? string.Empty).Trim();
        AppError? nameError = NameError(config, trimmed, excludeId: id);
        if (nameError is not null)
        {
            return Result<AppConfig>.Fail(nameError);
        }

        List<FanProfileConfig> profiles = new(config.Profiles);
        profiles[index] = profiles[index] with { Name = trimmed };
        return Result<AppConfig>.Ok(config with { Profiles = profiles });
    }

    /// <summary>删除方案；最后一个方案不允许删除，删的是默认方案时改选第一个。</summary>
    public static Result<AppConfig> Remove(AppConfig config, string id)
    {
        int index = config.Profiles.FindIndex(p => p.Id == id);
        if (index < 0)
        {
            return NotFound(id);
        }

        if (config.Profiles.Count <= 1)
        {
            return Fail(new AppError(
                ErrorCodes.Fc1007,
                ErrorSeverity.Warning,
                "不能删除最后一个方案"));
        }

        List<FanProfileConfig> profiles = new(config.Profiles);
        profiles.RemoveAt(index);
        string active = config.ActiveProfile == id ? profiles[0].Id : config.ActiveProfile;
        return Result<AppConfig>.Ok(config with { Profiles = profiles, ActiveProfile = active });
    }

    /// <summary>设为启动默认方案（不改变当前正在运行的引擎）。</summary>
    public static Result<AppConfig> SetDefault(AppConfig config, string id)
    {
        if (config.Profiles.All(p => p.Id != id))
        {
            return NotFound(id);
        }

        return Result<AppConfig>.Ok(config with { ActiveProfile = id });
    }

    /// <summary>校验并替换曲线方案的点。</summary>
    public static Result<AppConfig> SetCurve(AppConfig config, string id, List<FanCurvePointConfig> points)
    {
        int index = config.Profiles.FindIndex(p => p.Id == id);
        if (index < 0)
        {
            return NotFound(id);
        }

        FanProfileConfig profile = config.Profiles[index];
        if (profile.Kind != ProfileKinds.Curve)
        {
            return Fail(Invalid($"方案 {profile.Name} 不是曲线类型"));
        }

        bool ok = FanCurve.TryCreate(
            points.Select(p => new FanCurvePoint(p.Celsius, p.Rpm)),
            out _,
            out string? curveError);

        if (!ok)
        {
            return Fail(Invalid("曲线无效：" + curveError));
        }

        List<FanProfileConfig> profiles = new(config.Profiles);
        profiles[index] = profile with { Curve = points };
        return Result<AppConfig>.Ok(config with { Profiles = profiles });
    }

    /// <summary>校验并替换固定方案的转速。</summary>
    public static Result<AppConfig> SetFixedRpm(AppConfig config, string id, int rpm)
    {
        int index = config.Profiles.FindIndex(p => p.Id == id);
        if (index < 0)
        {
            return NotFound(id);
        }

        FanProfileConfig profile = config.Profiles[index];
        if (profile.Kind != ProfileKinds.Fixed)
        {
            return Fail(Invalid($"方案 {profile.Name} 不是固定转速类型"));
        }

        if (!TryValidateFixedRpm(rpm, out string? rpmError))
        {
            return Fail(Invalid(rpmError!));
        }

        List<FanProfileConfig> profiles = new(config.Profiles);
        profiles[index] = profile with { FixedRpm = rpm };
        return Result<AppConfig>.Ok(config with { Profiles = profiles });
    }

    public static bool TryValidateFixedRpm(int rpm, out string? error)
    {
        error = null;

        if (rpm < FanLimits.MinControlRpm || rpm > FanLimits.MaxFan0Rpm)
        {
            error = $"固定转速必须在 {FanLimits.MinControlRpm}–{FanLimits.MaxFan0Rpm} RPM：{rpm}";
            return false;
        }

        return true;
    }

    private static AppError? PowerError(PowerLimitSettingsConfig power)
    {
        PowerLimit limit = power.ToPowerLimit();
        if (!PowerLimitRules.TryValidate(limit, out string? error))
        {
            return Invalid("PL 参数非法：" + error);
        }

        if (!PowerLimitRules.IsEncodableSeconds(limit.DurationSeconds))
        {
            return Invalid($"时间窗只能取 1/2/4/8/16 s（硬件编码限制）：{limit.DurationSeconds}");
        }

        return null;
    }

    private static AppError? BatteryError(BatteryChargeSettingsConfig battery)
    {
        if (battery.Enabled && !BatteryChargeRules.TryValidate(battery.LimitPercent, out string? error))
        {
            return Invalid("电池充电上限非法：" + error);
        }

        return null;
    }

    private static AppError? NameError(AppConfig config, string trimmed, string? excludeId)
    {
        if (trimmed.Length == 0)
        {
            return Invalid("方案名称不能为空");
        }

        if (trimmed.Length > MaxNameLength)
        {
            return Invalid($"方案名称不能超过 {MaxNameLength} 个字符");
        }

        if (trimmed.Any(char.IsControl))
        {
            return Invalid("方案名称不能包含控制字符");
        }

        bool duplicate = config.Profiles.Any(p =>
            !string.Equals(p.Id, excludeId, StringComparison.Ordinal)
            && string.Equals(p.Name, trimmed, StringComparison.OrdinalIgnoreCase));

        return duplicate
            ? new AppError(ErrorCodes.Fc1006, ErrorSeverity.Warning, "方案名称重复：" + trimmed)
            : null;
    }

    private static string NewId(AppConfig config, string kind)
    {
        string baseId = kind == ProfileKinds.Fixed ? "fixed" : "custom";
        for (int i = 1; i <= config.Profiles.Count + 1; i++)
        {
            string candidate = $"{baseId}-{i}";
            if (config.Profiles.All(p => !string.Equals(p.Id, candidate, StringComparison.OrdinalIgnoreCase)))
            {
                return candidate;
            }
        }

        return baseId + "-" + Guid.NewGuid().ToString("N")[..6];
    }

    private static AppError Invalid(string message) =>
        new(ErrorCodes.Fc1001, ErrorSeverity.Warning, message);

    private static Result<AppConfig> Fail(AppError error) => Result<AppConfig>.Fail(error);

    private static Result<AppConfig> NotFound(string id) =>
        Result<AppConfig>.Fail(new AppError(
            ErrorCodes.Fc1005,
            ErrorSeverity.Warning,
            $"找不到方案：{id}"));
}
