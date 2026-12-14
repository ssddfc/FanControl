using FanControl.Abstractions;
using FanControl.Domain;
using FanControl.Drivers;
using FanControl.Drivers.Config;

namespace FanControl.Cli.Commands;

/// <summary>
/// PL 功耗墙：show 读取，set 写入，lock 写入并把锁定状态写进配置，unlock 解除锁定。
/// CLI 只在执行期间写硬件；漂移看门狗由常驻托盘程序运行。
/// </summary>
internal static class PlCommand
{
    public static int Run(string[] args, CliOptions options, CliReporter output)
    {
        string action = args.Length > 1 && !args[1].StartsWith('-') ? args[1] : "show";
        PowerLimit limit = new(options.Pl1, options.Pl2, options.PlSeconds);

        JsonConfigStore store = new(JsonConfigStore.DefaultPath);
        ConfigLoadResult loaded = store.Load();
        if (loaded.Warning is not null)
        {
            output.Write($"[警告] {loaded.Warning}");
        }

        AppConfig config = loaded.Config;

        switch (action)
        {
            case "show":
                return Show(config, output);

            case "set":
            case "lock":
                return SetOrLock(action, limit, config, store, options, output);

            case "unlock":
                return Unlock(config, store, options, output);

            default:
                output.Write("用法：fanctl pl show | fanctl pl set --pl1 30 --pl2 38 --pl-seconds 8 [--yes]");
                output.Write("      fanctl pl lock --pl1 30 --pl2 38 --pl-seconds 8 [--yes]   写入并写入配置锁定");
                output.Write("      fanctl pl unlock [--yes]   解除锁定（PL 当前值保持不变）");
                return 64;
        }
    }

    private static int Show(AppConfig config, CliReporter output)
    {
        PowerLimitSettingsConfig settings = config.PowerLimitFor(config.FindProfile(config.ActiveProfile));
        output.Write(
            settings.Locked
                ? $"配置：已锁定 PL1 {settings.Pl1Watts:0.#} W / PL2 {settings.Pl2Watts:0.#} W / {settings.DurationSeconds} s（看门狗在托盘程序内运行）"
                : "配置：未锁定");

        Result<MsrPowerLimit> created = MsrPowerLimit.Create();
        if (!created.IsOk)
        {
            output.Write($"MSR 不可用：{created.Error}");
            return 3;
        }

        using MsrPowerLimit power = created.Value;
        Result<PowerLimitState> state = power.Read();
        if (!state.IsOk)
        {
            output.Write($"读取失败：{state.Error}");
            return 3;
        }

        output.Write(
            $"当前 PL1 {state.Value.Pl1Watts:0.#} W   PL2 {state.Value.Pl2Watts:0.#} W   " +
            $"时间窗 {state.Value.DurationSeconds:0.#} s");
        return 0;
    }

    private static int SetOrLock(
        string action,
        PowerLimit limit,
        AppConfig config,
        JsonConfigStore store,
        CliOptions options,
        CliReporter output)
    {
        if (!PowerLimitRules.TryValidate(limit, out string? error))
        {
            output.Write($"参数非法：{error}");
            return 64;
        }

        int encodable = PowerLimitRules.NearestEncodableSeconds(limit.DurationSeconds);
        if (!PowerLimitRules.IsEncodableSeconds(limit.DurationSeconds))
        {
            output.Write($"时间窗只能取 1/2/4/8/16 s（硬件编码限制）：{limit.DurationSeconds}，最接近的是 {encodable} s");
            return 64;
        }

        output.Write(
            $"请求 PL1 {limit.Pl1Watts:0.#} W / PL2 {limit.Pl2Watts:0.#} W / {limit.DurationSeconds} s");

        if (!options.Confirmed)
        {
            output.Write(action == "lock"
                ? "[dry-run] 加 --yes 写入 MSR 0x610 并把锁定状态写进配置。"
                : "[dry-run] 加 --yes 写入 MSR 0x610。");
            return 0;
        }

        if (!TryApply(limit, output, out int code))
        {
            return code;
        }

        if (action == "set")
        {
            return 0;
        }

        PowerLimitSettingsConfig settings = new()
        {
            Pl1Watts = limit.Pl1Watts,
            Pl2Watts = limit.Pl2Watts,
            DurationSeconds = limit.DurationSeconds,
            Locked = true,
        };

        Result<Unit> save = store.Save(config.WithActiveProfileSettings(power: settings));
        if (!save.IsOk)
        {
            output.Write($"写入成功但保存配置失败：{save.Error}");
            return 3;
        }

        output.Write("已锁定：托盘程序每 10 s 检查一次漂移并重写（CLI 本身不常驻）。");
        return 0;
    }

    private static int Unlock(AppConfig config, JsonConfigStore store, CliOptions options, CliReporter output)
    {
        PowerLimitSettingsConfig current = config.PowerLimitFor(config.FindProfile(config.ActiveProfile));
        if (!current.Locked)
        {
            output.Write("当前未锁定，无需操作。");
            return 0;
        }

        output.Write("将解除 PL 锁定（PL 当前值保持不变）。");
        if (!options.Confirmed)
        {
            output.Write("[dry-run] 加 --yes 修改配置。");
            return 0;
        }

        PowerLimitSettingsConfig settings = current with { Locked = false };
        Result<Unit> save = store.Save(config.WithActiveProfileSettings(power: settings));
        output.Write(save.IsOk ? "已解除锁定" : $"保存失败：{save.Error}");
        return save.IsOk ? 0 : 3;
    }

    private static bool TryApply(PowerLimit limit, CliReporter output, out int code)
    {
        code = 0;

        Result<MsrPowerLimit> created = MsrPowerLimit.Create();
        if (!created.IsOk)
        {
            output.Write($"MSR 不可用：{created.Error}");
            code = 3;
            return false;
        }

        using MsrPowerLimit power = created.Value;
        Result<Unit> apply = power.Apply(limit);
        if (!apply.IsOk)
        {
            output.Write($"写入失败：{apply.Error}");
            code = 4;
            return false;
        }

        Result<PowerLimitState> after = power.Read();
        if (!after.IsOk)
        {
            output.Write($"回读失败：{after.Error}");
            code = 4;
            return false;
        }

        output.Write(
            $"写入后 PL1 {after.Value.Pl1Watts:0.#} W   PL2 {after.Value.Pl2Watts:0.#} W   " +
            $"时间窗 {after.Value.DurationSeconds:0.#} s");

        bool consistent = Math.Abs(after.Value.Pl1Watts - limit.Pl1Watts) <= 0.2
            && Math.Abs(after.Value.Pl2Watts - limit.Pl2Watts) <= 0.2;
        output.Write(consistent ? "回读一致" : "回读不一致（固件可能改写；锁定后由看门狗重写）");

        code = consistent ? 0 : 4;
        return true;
    }
}
