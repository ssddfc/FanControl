using FanControl.Abstractions;
using FanControl.Domain;
using FanControl.Drivers;

namespace FanControl.Cli.Commands;

/// <summary>PL 功耗墙：show 读取，set 校验后写入并回读。</summary>
internal static class PlCommand
{
    public static int Run(string[] args, CliOptions options, CliReporter output)
    {
        string action = args.Length > 1 && !args[1].StartsWith('-') ? args[1] : "show";

        PowerLimit limit = new(options.Pl1, options.Pl2, options.PlSeconds);

        if (action == "set")
        {
            if (!PowerLimitRules.TryValidate(limit, out string? error))
            {
                output.Write($"参数非法：{error}");
                return 64;
            }

            int encodable = PowerLimitRules.NearestEncodableSeconds(options.PlSeconds);
            output.Write($"请求 PL1 {limit.Pl1Watts:0.#} W / PL2 {limit.Pl2Watts:0.#} W / {limit.DurationSeconds} s（硬件可编码 {encodable} s）");

            if (!options.Confirmed)
            {
                output.Write("[dry-run] 加 --yes 写入 MSR 0x610。");
                return 0;
            }
        }

        Result<MsrPowerLimit> created = MsrPowerLimit.Create();
        if (!created.IsOk)
        {
            output.Write($"MSR 不可用：{created.Error}");
            return 3;
        }

        using MsrPowerLimit power = created.Value;

        switch (action)
        {
            case "show":
            {
                Result<PowerLimitState> state = power.Read();
                if (!state.IsOk)
                {
                    output.Write($"读取失败：{state.Error}");
                    return 3;
                }

                output.Write($"PL1 {state.Value.Pl1Watts:0.#} W   PL2 {state.Value.Pl2Watts:0.#} W   时间窗 {state.Value.DurationSeconds:0.#} s");
                return 0;
            }

            case "set":
            {
                Result<Unit> apply = power.Apply(limit);
                if (!apply.IsOk)
                {
                    output.Write($"写入失败：{apply.Error}");
                    return 4;
                }

                Result<PowerLimitState> after = power.Read();
                if (!after.IsOk)
                {
                    output.Write($"回读失败：{after.Error}");
                    return 4;
                }

                output.Write($"写入后 PL1 {after.Value.Pl1Watts:0.#} W   PL2 {after.Value.Pl2Watts:0.#} W   时间窗 {after.Value.DurationSeconds:0.#} s");
                bool consistent = Math.Abs(after.Value.Pl1Watts - limit.Pl1Watts) <= 0.2
                    && Math.Abs(after.Value.Pl2Watts - limit.Pl2Watts) <= 0.2;
                output.Write(consistent ? "回读一致" : "回读不一致（固件可能改写）");
                return consistent ? 0 : 4;
            }

            default:
                output.Write("用法：fanctl pl show | fanctl pl set --pl1 30 --pl2 38 --pl-seconds 8 [--yes]");
                return 64;
        }
    }
}
