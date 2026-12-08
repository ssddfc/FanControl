using FanControl.Abstractions;
using FanControl.Drivers.Logging;

namespace FanControl.App;

/// <summary>小工具：以普通进程方式运行无界面引擎（ONSTART 任务兜底用）。</summary>
internal static class BootEngine
{
    public static int Run(AppConfig config, string configPath, string lockPath, string stopPath)
        => HeadlessEngine.Run(config, configPath, lockPath, stopPath, CancellationToken.None);
}
