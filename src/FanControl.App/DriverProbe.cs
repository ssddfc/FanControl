using FanControl.Abstractions;
using FanControl.Drivers;

namespace FanControl.App;

/// <summary>
/// 探测 PawnIO 与 inpoutx64 是否可打开；用于服务/托盘在启动时等待驱动就绪。
/// </summary>
internal static class DriverProbe
{
    private const string PawnIoService = "PawnIO";
    private const string InpOutService = "inpoutx64";

    public static bool IsReady()
    {
        try
        {
            Result<InpOutClient> io = InpOutClient.Open();
            if (!io.IsOk)
            {
                return false;
            }

            io.Value.Dispose();

            Result<CpuTemperatureSource> temperature = CpuTemperatureSource.Create();
            if (!temperature.IsOk)
            {
                return false;
            }

            temperature.Value.Dispose();
            return true;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// 反复探测直到两个驱动都可用或超时。P-16：全新系统装完 .NET/驱动后直接启动引擎，
    /// 首次启动会失败并停在 Stopped，界面只显示“Stopped”，用户看不出原因。
    /// 驱动服务根本没装时不等待（等也等不到），直接返回 false 让调用方报错。
    /// </summary>
    public static bool WaitUntilReady(TimeSpan timeout, Action<string>? log = null)
    {
        if (IsReady())
        {
            return true;
        }

        string? missing = MissingService();
        if (missing is not null)
        {
            log?.Invoke($"驱动未安装：{missing}，不等待");
            return false;
        }

        log?.Invoke($"驱动未就绪，最多等 {timeout.TotalSeconds:0} s");
        return WaitUntil(IsReady, timeout, TimeSpan.FromMilliseconds(300), log);
    }

    /// <summary>可注入的等待实现，便于无硬件单测。</summary>
    public static bool WaitUntil(Func<bool> probe, TimeSpan timeout, TimeSpan interval, Action<string>? log = null)
    {
        DateTime deadline = DateTime.UtcNow + timeout;
        while (true)
        {
            if (probe())
            {
                log?.Invoke("驱动已就绪");
                return true;
            }

            if (DateTime.UtcNow >= deadline)
            {
                log?.Invoke($"等待驱动超时（{timeout.TotalSeconds:0} s）");
                return false;
            }

            Thread.Sleep(interval);
        }
    }

    private static string? MissingService()
    {
        if (!ServiceInstalled(PawnIoService))
        {
            return PawnIoService;
        }

        if (!ServiceInstalled(InpOutService))
        {
            return InpOutService;
        }

        return null;
    }

    /// <summary>只看“服务是否存在”，不看运行状态（sc query 1060 = 服务不存在）。</summary>
    private static bool ServiceInstalled(string serviceName)
    {
        try
        {
            using Microsoft.Win32.RegistryKey? key = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(
                @"SYSTEM\CurrentControlSet\Services\" + serviceName);
            return key is not null;
        }
        catch
        {
            return false;
        }
    }
}
