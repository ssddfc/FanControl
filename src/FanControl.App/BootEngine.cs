using FanControl.Abstractions;
using FanControl.Drivers.Logging;

namespace FanControl.App;

/// <summary>
/// 开机无界面引擎：由 ONSTART 计划任务以 SYSTEM 启动，先于登录接管风扇。
/// 通过“锁文件 + 停止文件”与登录后的 GUI 交接，保证同一时刻只有一个进程写 EC。
/// </summary>
internal static class BootEngine
{
    public static int Run(AppConfig config, string configPath, string lockPath, string stopPath)
    {
        string? directory = Path.GetDirectoryName(lockPath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        FileStream? lockStream;
        try
        {
            lockStream = new FileStream(lockPath, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
        }
        catch (IOException)
        {
            FileLog.Warn("boot", "已有引擎持有锁，本进程退出");
            return 2;
        }

        using (lockStream)
        {
            try
            {
                if (File.Exists(stopPath))
                {
                    File.Delete(stopPath);
                }
            }
            catch
            {
                // 旧停止文件删不掉也不影响后续判断
            }

            using RuntimeController runtime = new(config, configPath, persistActive: false);

            if (!runtime.StartProfile(config.ActiveProfile))
            {
                FileLog.Error("boot", "无界面引擎启动失败：" + runtime.Status);
                return 3;
            }

            FileLog.Info("boot", "无界面引擎已接管：" + config.ActiveProfile);

            DateTime deadline = DateTime.UtcNow.AddMinutes(15);
            while (DateTime.UtcNow < deadline)
            {
                if (File.Exists(stopPath))
                {
                    break;
                }

                Thread.Sleep(100);
            }

            runtime.RestoreAuto();
            FileLog.Info("boot", "交接完成：恢复自动并退出");

            try
            {
                File.Delete(stopPath);
            }
            catch
            {
                // 忽略
            }

            return 0;
        }
    }
}
