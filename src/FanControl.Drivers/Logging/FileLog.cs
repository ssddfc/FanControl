using System.Text;

namespace FanControl.Drivers.Logging;

/// <summary>按天滚动的极简文件日志；永不抛异常，写失败直接丢弃。</summary>
public static class FileLog
{
    private static readonly object Gate = new();
    private static string _directoryPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "FanControl", "logs");

    /// <summary>切换日志目录（开机引擎以 SYSTEM 运行时写入 ProgramData）。</summary>
    public static void Configure(string directory)
    {
        if (!string.IsNullOrWhiteSpace(directory))
        {
            _directoryPath = directory;
        }
    }

    public static void Info(string category, string message) => Write("INFO", category, message);

    public static void Warn(string category, string message) => Write("WARN", category, message);

    public static void Error(string category, string message) => Write("ERROR", category, message);

    public static string DirectoryName => _directoryPath;

    private static void Write(string level, string category, string message)
    {
        try
        {
            lock (Gate)
            {
                Directory.CreateDirectory(_directoryPath);
                string path = Path.Combine(_directoryPath, $"fancontrol-{DateTime.Now:yyyyMMdd}.log");
                string line = $"{DateTime.Now:HH:mm:ss.fff} {level,-5} {category,-10} {message}{Environment.NewLine}";

                if (File.Exists(path) && new FileInfo(path).Length > 5 * 1024 * 1024)
                {
                    File.Move(path, path + ".old", overwrite: true);
                }
                File.AppendAllText(path, line, new UTF8Encoding(false));
                Cleanup();
            }
        }
        catch
        {
            // 日志失败不影响程序
        }
    }

    private static void Cleanup()
    {
        try
        {
            DateTime limit = DateTime.Now.AddDays(-14);
            foreach (string file in Directory.GetFiles(_directoryPath, "fancontrol-*.log"))
            {
                if (File.GetLastWriteTime(file) < limit)
                {
                    File.Delete(file);
                }
            }
        }
        catch
        {
            // 清理失败忽略
        }
    }
}
