using System.Diagnostics;

namespace FanControl.Drivers;

/// <summary>
/// 启动内核驱动服务。inpoutx64 / PawnIO 默认是 DEMAND_START，重启后不会自动加载；
/// 设备打开失败（Win32=2）时用系统自带 sc.exe 兜底拉起，避免开机接管失败。
/// 调用方需要管理员权限（FanControl 进程本身就是提权的）。
/// </summary>
public static class DriverService
{
    /// <summary>返回 true 表示服务已在运行或已成功启动；1056 = 服务已在运行。</summary>
    public static bool TryStart(string serviceName, TimeSpan timeout)
    {
        try
        {
            ProcessStartInfo info = new("sc.exe", $"start {serviceName}")
            {
                CreateNoWindow = true,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            };

            using Process? process = Process.Start(info);
            if (process is null)
            {
                return false;
            }

            process.OutputDataReceived += (_, _) => { };
            process.ErrorDataReceived += (_, _) => { };
            process.BeginOutputReadLine();
            process.BeginErrorReadLine();

            if (!process.WaitForExit((int)Math.Max(1000, timeout.TotalMilliseconds)))
            {
                try
                {
                    process.Kill();
                }
                catch
                {
                    // 进程可能已退出
                }

                return false;
            }

            return process.ExitCode == 0 || process.ExitCode == 1056;
        }
        catch
        {
            return false;
        }
    }
}
