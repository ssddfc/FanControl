using System.Reflection;
using System.Text;
using FanControl.Cli;
using FanControl.Cli.Commands;

Console.OutputEncoding = Encoding.UTF8;

if (args.Contains("--version"))
{
    Assembly assembly = typeof(CliOptions).Assembly;
    string version = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
        ?? assembly.GetName().Version?.ToString()
        ?? "unknown";
    Console.WriteLine($"fanctl {version}");
    return 0;
}

CliOptions options = CliOptions.Parse(args);
CliReporter output = new();

string command = args.Length > 0 && !args[0].StartsWith('-') ? args[0] : "doctor";

int exitCode = command switch
{
    "doctor" => TelemetryCommands.Doctor(options.Json, output),
    "write-test" => WriteCommands.WriteTest(options.Raw, options.Seconds, options.Confirmed, output),
    "auto" => TelemetryCommands.Auto(output),
    "sweep" => TelemetryCommands.Sweep(options.Values, options.Seconds, options.Confirmed, output),
    "rpm-test" => TelemetryCommands.RpmTest(options.RpmTarget, options.Seconds, options.Confirmed, output),
    "target" => WriteCommands.TargetTest(options.RpmTarget, options.Seconds, options.Confirmed, output),
    "control" => WriteCommands.ControlTest(options.Duration, options.Confirmed, output),
    "mic" => MicCommand.MicTest(options.MicDevice, options.Seconds, options.ListDevices, output),
    "config" => ConfigCommand.Run(args, options, output),
    "apply" => ApplyCommand.Run(options, output),
    "pl" => PlCommand.Run(args, options, output),
    "battery" => BatteryCommand.Run(args, options, output),
    "curve" => CurveCommand.Run(args, options, output),
    "profile" => ProfileCommand.Run(args, options, output),
    "stall" => AcousticTests.Stall(output.Write, options.MicDevice, options.StallFrom, options.StallTo, options.StallStep, options.StallHold, options.Confirmed),
    "pulse" => AcousticTests.Pulse(output.Write, options.Duration, options.BurstSeconds, options.IntervalSeconds, options.MicDevice, options.Confirmed),
    "loadtest" => LoadTestCommand.LoadTest(options.Duration, options.CsvPath, options.Confirmed, output),
    _ => Usage(),
};

output.Save(options.OutPath);
return exitCode;

int Usage()
{
    Console.WriteLine("fanctl 0.1.0-dev");
    Console.WriteLine("用法：");
    Console.WriteLine("  fanctl doctor [--json] [--out <文件>]   读取温度/转速/模式并汇报");
    Console.WriteLine("  fanctl write-test [--raw 30-193] [--seconds N] [--yes] [--out <文件>]");
    Console.WriteLine("      受控写入测试：写 raw → 保持 N 秒 → 读转速 → D5/10 恢复自动");
    Console.WriteLine("      不带 --yes 只打印计划（dry-run）");
    Console.WriteLine("  fanctl auto [--out <文件>]   发送 D5/10 并观察 30 秒转速回落");
    Console.WriteLine("  fanctl sweep --values 30,60,90,120 [,..] [--seconds N] [--yes] [--out <文件>]");
    Console.WriteLine("      梯度写入并打印原始高低字节，用于校准转速读取");
    Console.WriteLine("  fanctl rpm-test --rpm 5000 [--seconds N] [--yes] [--out <文件>]");
    Console.WriteLine("      用 D7/D8 设定目标转速，验证转速编码（读取原始字节）");
    Console.WriteLine("  fanctl loadtest [--duration 120] [--csv <文件>] [--yes] [--out <文件>]");
    Console.WriteLine("      满核负载 + 自动模式下监测功耗/温度/转速，输出 CSV 与峰值");
    Console.WriteLine("  fanctl target --rpm 9000 [--seconds N] [--yes] [--out <文件>]");
    Console.WriteLine("      按 7163/6933 硬上限限幅后下发目标转速，验证不会超峰");
    Console.WriteLine("  fanctl control [--duration N] [--yes] [--out <文件>]");
    Console.WriteLine("      闭环控制：温度 → 曲线 → 限幅 → 限速 → D7/D8，观察跟踪后恢复自动");
    Console.WriteLine("  fanctl mic --list | --device N [--seconds N]   麦克风设备列表/电平（dBFS）");
    Console.WriteLine("  fanctl stall --from 3000 --to 600 --step 200 --hold 5 [--device N] [--yes]");
    Console.WriteLine("      逐档降速，声学+转速判定最低不停转速与停转阈值");
    Console.WriteLine("  fanctl pulse [--duration 40] [--burst 2] [--interval 10] [--yes]");
    Console.WriteLine("      闭环下注入瞬时负载，检测转速“冲高后骤降”的脉冲");
    Console.WriteLine("  fanctl config show|path|reset [--yes]   查看/定位/重置配置");
    Console.WriteLine("  fanctl apply [--profile id] [--duration N] [--yes]   按配置方案跑闭环控制");
    Console.WriteLine("  fanctl pl show | pl set --pl1 30 --pl2 38 --pl-seconds 8 [--yes]   PL 功耗墙");
    Console.WriteLine("  fanctl pl lock --pl1 30 --pl2 38 --pl-seconds 8 [--yes]   写入并锁定（漂移看门狗）");
    Console.WriteLine("  fanctl pl unlock [--yes]   解除 PL 锁定");
    Console.WriteLine("  fanctl battery show | battery set --limit 80 [--yes] | battery off [--yes]   电池充电上限（80–100%）");
    Console.WriteLine("  fanctl curve show | curve set --profile id --points \"40:1500,60:3000\" [--yes]   自定义曲线");
    Console.WriteLine("  fanctl profile list | add --name 名称 [--kind curve|fixed] [--rpm 2500] |");
    Console.WriteLine("          rename --profile id --name 名称 | delete --profile id | default --profile id   [--yes]");
    return 64;
}
