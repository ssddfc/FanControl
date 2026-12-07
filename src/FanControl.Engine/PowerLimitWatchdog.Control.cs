using FanControl.Abstractions;
using FanControl.Domain;

namespace FanControl.Engine;

public sealed partial class PowerLimitWatchdog
{
    /// <summary>停止后台检查并解除锁定；保留当前 PL，不回滚写入。</summary>
    public void Stop() => StopCore("已解除 PL 锁定", LogLevel.Info);

    private void Loop(CancellationToken token)
    {
        while (!token.IsCancellationRequested)
        {
            try
            {
                Tick();
            }
            catch (Exception ex)
            {
                _log.Write(LogLevel.Fatal, "pl", "PL 看门狗未预期异常：" + ex);
            }

            token.WaitHandle.WaitOne(_interval);
        }
    }

    private void RegisterFailure(string message)
    {
        int failures;
        lock (_gate)
        {
            failures = ++_consecutiveFailures;
        }

        LogLevel level = failures >= MaxConsecutiveFailures ? LogLevel.Error : LogLevel.Warn;
        _log.Write(level, "pl", $"{message}（连续失败 {failures} 次）");
        Publish(true, _clock.Now, null, message);

        if (failures >= MaxConsecutiveFailures)
        {
            StopCore($"PL 看门狗连续 {failures} 次失败，已停止：{message}", LogLevel.Error);
        }
    }

    private void StopCore(string message, LogLevel level)
    {
        CancellationTokenSource? cts;
        Thread? thread;

        lock (_gate)
        {
            cts = _cts;
            thread = _thread;
            _cts = null;
            _thread = null;
            _desired = null;
            _consecutiveFailures = 0;
            _consecutiveRewrites = 0;
        }

        cts?.Cancel();
        bool fromWatchdogThread = thread is not null && thread == Thread.CurrentThread;
        if (thread is not null && !fromWatchdogThread)
        {
            thread.Join(TimeSpan.FromSeconds(2));
        }

        // 在自身线程停止时不能 Dispose：Loop 还要用 token.WaitHandle 退出等待。
        if (!fromWatchdogThread)
        {
            cts?.Dispose();
        }

        if (level != LogLevel.Info)
        {
            _log.Write(level, "pl", message);
        }

        Publish(false, _status.CheckedAt, null, message);
    }

    private void Publish(bool enabled, DateTimeOffset? checkedAt, PowerLimitState? state, string? message)
    {
        PowerLimitWatchdogStatus status = new(
            enabled,
            checkedAt,
            state?.Pl1Watts,
            state?.Pl2Watts,
            state?.DurationSeconds,
            Volatile.Read(ref _driftCount),
            Volatile.Read(ref _rewriteCount),
            message);

        Volatile.Write(ref _status, status);
    }
}
