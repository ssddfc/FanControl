using FanControl.Abstractions;
using FanControl.Domain;
using FanControl.Drivers;
using FanControl.Drivers.Config;
using FanControl.Drivers.Ec;

namespace FanControl.Cli.Commands;

/// <summary>
/// 电池充电上限：show 只读 EC，set 写入并落盘配置，off 关闭上限（恢复满充）。
/// 协议见 docs/HARDWARE.md §9（PM2 厂商命令 F1/F2/F3）。
/// CLI 只在执行期间写 EC；托盘程序启动时按配置重放一次。
/// </summary>
internal static class BatteryCommand
{
    public static int Run(string[] args, CliOptions options, CliReporter output)
    {
        string action = args.Length > 1 && !args[1].StartsWith('-') ? args[1] : "show";

        return action switch
        {
            "show" => Show(output),
            "set" => Set(options, output),
            "off" => Off(options, output),
            _ => Usage(output),
        };
    }

    private static int Usage(CliReporter output)
    {
        output.Write("用法：fanctl battery show");
        output.Write("      fanctl battery set --limit 80 [--yes]   设置充电上限（80–100%，100=关闭）");
        output.Write("      fanctl battery off [--yes]             关闭上限，恢复满充");
        return 64;
    }

    private static int Show(CliReporter output)
    {
        JsonConfigStore store = new(JsonConfigStore.DefaultPath);
        ConfigLoadResult loaded = store.Load();
        BatteryChargeSettingsConfig current = loaded.Config.BatteryChargeFor(
            loaded.Config.FindProfile(loaded.Config.ActiveProfile));
        output.Write(current.Enabled
            ? $"配置：启用，上限 {current.LimitPercent}%"
            : "配置：关闭（充满 100%）");

        Result<InpOutClient> port = InpOutClient.Open();
        if (!port.IsOk)
        {
            output.Write($"驱动不可用：{port.Error}");
            return 3;
        }

        using InpOutClient client = port.Value;
        EcController ec = new(new InpOutPortIo(client), new SystemClock());
        Result<Unit> init = ec.Initialize();
        if (!init.IsOk)
        {
            output.Write($"EC 初始化失败：{init.Error}");
            return 3;
        }

        Result<BatteryChargeState> state = ec.ReadBatteryLimit();
        if (!state.IsOk)
        {
            output.Write($"读取失败：{state.Error}");
            return 3;
        }

        output.Write(
            $"EC：enabled={state.Value.Enabled}  下限(停止充电)={state.Value.LowerPercent}%  " +
            $"上限={state.Value.UpperPercent}%");
        return 0;
    }

    private static int Set(CliOptions options, CliReporter output)
    {
        int percent = options.LimitPercent;
        if (!BatteryChargeRules.TryValidate(percent, out string? error))
        {
            output.Write($"参数非法：{error}");
            return 64;
        }

        bool enabled = BatteryChargeRules.IsLimitActive(percent);
        output.Write(enabled
            ? $"请求：充电到 {percent}% 停止（上限写 100%）"
            : "请求：上限 100%（关闭充电上限，恢复满充）");

        if (!options.Confirmed)
        {
            output.Write("[dry-run] 加 --yes 写入 EC（PM2 F1/F2/F3）并保存配置。");
            return 0;
        }

        return Apply(options, output, enabled, percent);
    }

    private static int Off(CliOptions options, CliReporter output)
    {
        output.Write("请求：关闭充电上限，恢复满充（enabled=0，阈值 0/0/0）");
        if (!options.Confirmed)
        {
            output.Write("[dry-run] 加 --yes 写入 EC 并保存配置。");
            return 0;
        }

        return Apply(options, output, false, 0);
    }

    private static int Apply(CliOptions options, CliReporter output, bool enabled, int percent)
    {
        JsonConfigStore store = new(JsonConfigStore.DefaultPath);
        ConfigLoadResult loaded = store.Load();

        Result<InpOutClient> port = InpOutClient.Open();
        if (!port.IsOk)
        {
            output.Write($"驱动不可用：{port.Error}");
            return 3;
        }

        using InpOutClient client = port.Value;
        EcController ec = new(new InpOutPortIo(client), new SystemClock());
        Result<Unit> init = ec.Initialize();
        if (!init.IsOk)
        {
            output.Write($"EC 初始化失败：{init.Error}");
            return 3;
        }

        Result<Unit> applied = enabled ? ec.SetBatteryLimit(percent) : ec.DisableBatteryLimit();
        if (!applied.IsOk)
        {
            output.Write($"写入失败：{applied.Error}");
            return 4;
        }

        Result<BatteryChargeState> state = ec.ReadBatteryLimit();
        if (!state.IsOk)
        {
            output.Write($"回读失败：{state.Error}");
            return 4;
        }

        output.Write(
            $"写入后：enabled={state.Value.Enabled}  下限={state.Value.LowerPercent}%  上限={state.Value.UpperPercent}%");

        BatteryChargeSettingsConfig current = loaded.Config.BatteryChargeFor(
            loaded.Config.FindProfile(loaded.Config.ActiveProfile));
        BatteryChargeSettingsConfig battery = new()
        {
            Enabled = enabled,
            LimitPercent = enabled ? percent : current.LimitPercent,
        };

        Result<Unit> save = store.Save(loaded.Config.WithActiveProfileSettings(battery: battery));
        output.Write(save.IsOk ? "已保存配置" : $"写入成功但保存配置失败：{save.Error}");
        return save.IsOk ? 0 : 3;
    }
}
