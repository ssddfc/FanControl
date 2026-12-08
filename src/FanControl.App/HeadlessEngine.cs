using FanControl.Abstractions;
using FanControl.Drivers.Logging;

namespace FanControl.App;

/// <summary>
/// 无界面引擎的公共实现：开机任务与服务共用。
/// 持有锁文件表示“唯一引擎”；收到停止信号（GUI 交接或服务停止）后恢复自动并释放锁。
/// </summary>
internal static class HeadlessEngine
{
    public static int Run(
        AppConfig config,
        string configPath,
        string lockPath,
        string stopPath,
        CancellationToken cancellationToken,
        bool waitForDrivers = false)
    {
        string? directory = Path.GetDirectoryName(lockPath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        if (waitForDrivers)
        {
            DateTime ready = DateTime.UtcNow.AddSeconds(20);
            while (!DriverProbe.IsReady())
            {
                if (DateTime.UtcNow >= ready)
                {
                    FileLog.Error("engine", "等待驱动就绪超时（20 s）");
                    return 4;
                }

                Thread.Sleep(300);
            }

            FileLog.Info("engine", "驱动已就绪，开始接管");
        }

        FileStream? lockStream;
        try
        {
            lockStream = new FileStream(lockPath, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
        }
        catch (IOException)
        {
            FileLog.Warn("engine", "已有引擎持有锁，本进程退出");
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
                // 旧停止文件删不掉不影响后续判断
            }

            using RuntimeController runtime = new(config, configPath, persistActive: false);

            if (!runtime.StartProfile(config.ActiveProfile))
            {
                FileLog.Error("engine", "无界面引擎启动失败：" + runtime.Status);
                return 3;
            }

            FileLog.Info("engine", "无界面引擎已接管：" + config.ActiveProfile);

            while (!cancellationToken.IsCancellationRequested)
            {
                if (File.Exists(stopPath))
                {
                    break;
                }

                cancellationToken.WaitHandle.WaitOne(100);
            }

            runtime.RestoreAuto();
            FileLog.Info("engine", "无界面引擎恢复自动并释放锁");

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
