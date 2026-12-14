using FanControl.Domain;

namespace FanControl.Abstractions;

/// <summary>
/// UI「应用」的统一草稿合成：把当前方案（风扇曲线/固定转速 + 功耗墙 + 电池充电上限）写成一份新配置。
/// 只做校验与组装，不写盘、不碰硬件；错误信息可直接展示给用户。
/// 应用语义：一次点击提交整套方案，方案是风扇 + 功耗 + 电池的完整组合。
/// </summary>
public static class ConfigDraftComposer
{
    public static Result<AppConfig> Compose(
        AppConfig config,
        string profileId,
        IReadOnlyList<FanCurvePointConfig>? curvePoints,
        int? fixedRpm,
        double pl1Watts,
        double pl2Watts,
        int durationSeconds,
        bool locked,
        bool? batteryEnabled = null,
        int? batteryLimitPercent = null)
    {
        int index = config.Profiles.FindIndex(p => p.Id == profileId);
        if (index < 0)
        {
            return Result<AppConfig>.Fail(new AppError(
                ErrorCodes.Fc1005,
                ErrorSeverity.Warning,
                "找不到方案：" + profileId));
        }

        FanProfileConfig profile = config.Profiles[index];
        Result<AppConfig> edited;
        if (profile.Kind == ProfileKinds.Fixed)
        {
            if (fixedRpm is not { } rpm)
            {
                return Result<AppConfig>.Fail(Invalid("固定转速方案需要 fixedRpm"));
            }

            edited = ProfileEditor.SetFixedRpm(config, profileId, rpm);
        }
        else
        {
            if (curvePoints is null)
            {
                return Result<AppConfig>.Fail(Invalid("曲线方案缺少曲线点"));
            }

            edited = ProfileEditor.SetCurve(config, profileId, curvePoints.ToList());
        }

        if (!edited.IsOk)
        {
            return edited;
        }

        PowerLimit limit = new(pl1Watts, pl2Watts, durationSeconds);
        if (!PowerLimitRules.TryValidate(limit, out string? plError))
        {
            return Result<AppConfig>.Fail(new AppError(
                ErrorCodes.Fc3002,
                ErrorSeverity.Warning,
                "PL 参数非法：" + plError));
        }

        if (!PowerLimitRules.IsEncodableSeconds(limit.DurationSeconds))
        {
            return Result<AppConfig>.Fail(new AppError(
                ErrorCodes.Fc3002,
                ErrorSeverity.Warning,
                "时间窗只能取 1/2/4/8/16 s（硬件编码限制）：" + limit.DurationSeconds));
        }

        BatteryChargeSettingsConfig currentBattery = config.BatteryChargeFor(profile);
        BatteryChargeSettingsConfig battery = new()
        {
            Enabled = batteryEnabled ?? currentBattery.Enabled,
            LimitPercent = batteryLimitPercent ?? currentBattery.LimitPercent,
        };

        if (battery.Enabled && !BatteryChargeRules.TryValidate(battery.LimitPercent, out string? batteryError))
        {
            return Result<AppConfig>.Fail(new AppError(
                ErrorCodes.Fc6004,
                ErrorSeverity.Warning,
                "电池充电上限非法：" + batteryError));
        }

        PowerLimitSettingsConfig settings = new()
        {
            Pl1Watts = limit.Pl1Watts,
            Pl2Watts = limit.Pl2Watts,
            DurationSeconds = limit.DurationSeconds,
            Locked = locked,
        };

        FanProfileConfig updatedProfile = edited.Value.Profiles[index] with
        {
            PowerLimit = settings,
            BatteryCharge = battery,
        };
        List<FanProfileConfig> profiles = new(edited.Value.Profiles) { [index] = updatedProfile };
        return Result<AppConfig>.Ok(edited.Value with
        {
            Profiles = profiles,
            ActiveProfile = profileId,
            PowerLimit = settings,
            BatteryCharge = battery,
        });
    }

    private static AppError Invalid(string message) =>
        new(ErrorCodes.Fc1001, ErrorSeverity.Warning, message);
}
