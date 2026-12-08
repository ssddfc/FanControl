using System.Diagnostics;

namespace FanControl.App;

/// <summary>GUI 与开机引擎的交接：停止文件 + 锁文件，跨会话（SYSTEM → 用户）可用。</summary>
internal static class EngineHandoff
{
    public static string DataDirectory => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "FanControl");

    public static string LockPath => Path.Combine(DataDirectory, "engine.lock");

    public static string StopPath => Path.Combine(DataDirectory, "engine.stop");

    public static string BootLogDirectory => Path.Combine(DataDirectory, "logs");

    /// <summary>等待开机引擎释放锁；返回 false 表示超时（调用方决定是否继续）。</summary>
    public static bool WaitForRelease(string lockPath, string stopPath, TimeSpan timeout, out string detail)
    {
        detail = "没有开机引擎";

        if (!File.Exists(lockPath))
        {
            return true;
        }

        if (TryLock(lockPath))
        {
            detail = "锁文件已空闲（引擎未运行）";
            SafeDelete(stopPath);
            return true;
        }

        try
        {
            File.WriteAllText(stopPath, DateTime.Now.ToString("O"));
        }
        catch (Exception ex)
        {
            detail = "写停止文件失败：" + ex.Message;
            return false;
        }

        Stopwatch watch = Stopwatch.StartNew();
        while (watch.Elapsed < timeout)
        {
            if (TryLock(lockPath))
            {
                SafeDelete(stopPath);
                detail = $"开机引擎已交接（{watch.ElapsedMilliseconds} ms）";
                return true;
            }

            Thread.Sleep(50);
        }

        detail = $"等待开机引擎退出超时（{timeout.TotalSeconds:0} s）";
        return false;
    }

    private static bool TryLock(string path)
    {
        try
        {
            using FileStream stream = new(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
            return true;
        }
        catch (IOException)
        {
            return false;
        }
        catch (UnauthorizedAccessException)
        {
            return false;
        }
    }

    private static void SafeDelete(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch
        {
            // 忽略
        }
    }
}
