using FanControl.Abstractions;

namespace FanControl.Drivers.Logging;

/// <summary>把 <see cref="ILog"/> 接到按天文件日志；Engine 与 PL 看门狗共用。</summary>
public sealed class FileLogAdapter : ILog
{
    public static readonly FileLogAdapter Instance = new();

    public void Write(LogLevel level, string category, string message)
    {
        switch (level)
        {
            case LogLevel.Debug or LogLevel.Info:
                FileLog.Info(category, message);
                break;
            case LogLevel.Warn:
                FileLog.Warn(category, message);
                break;
            default:
                FileLog.Error(category, message);
                break;
        }
    }
}
