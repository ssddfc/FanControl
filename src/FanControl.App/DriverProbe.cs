using FanControl.Abstractions;
using FanControl.Drivers;

namespace FanControl.App;

/// <summary>探测 PawnIO 与 inpoutx64 是否可打开；用于服务在开机早期等待驱动就绪。</summary>
internal static class DriverProbe
{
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
}
