using System.Diagnostics;

namespace FanControl.App;

/// <summary>用计划任务实现开机自启：ONLOGON + 最高权限，登录后立即接管，不弹 UAC。</summary>
internal static class AutoStart
{
    private const string TaskName = "FanControl";

    public static bool IsEnabled() => Run($"schtasks /Query /TN {TaskName}") == 0;

    public static bool Enable(string executable)
    {
        string taskCommand = $"\\\"{executable}\\\" --tray";
        string arguments = $"/Create /F /SC ONLOGON /RL HIGHEST /TN {TaskName} /TR \"{taskCommand}\"";
        return Run(arguments) == 0;
    }

    public static bool Disable() => Run($"/Delete /F /TN {TaskName}") == 0;

    private static int Run(string arguments)
    {
        try
        {
            using Process process = Process.Start(new ProcessStartInfo("schtasks.exe", arguments)
            {
                CreateNoWindow = true,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            })!;

            process.WaitForExit(5000);
            return process.ExitCode;
        }
        catch
        {
            return -1;
        }
    }
}
