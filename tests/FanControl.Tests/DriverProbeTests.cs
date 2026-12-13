using System.Diagnostics;
using FanControl.App;

namespace FanControl.Tests;

/// <summary>驱动等待逻辑本身不碰硬件，用注入的探测函数验证（P-16）。</summary>
public static class DriverProbeTests
{
    [Test]
    public static void DriverProbe_WaitUntil_ReturnsWhenReady()
    {
        int calls = 0;
        bool ready = DriverProbe.WaitUntil(
            () => ++calls >= 3,
            TimeSpan.FromSeconds(2),
            TimeSpan.FromMilliseconds(10));

        Check.True(ready, "第 3 次探测就绪时应返回 true");
        Check.True(calls >= 3, $"应至少探测 3 次，实际 {calls}");
    }

    [Test]
    public static void DriverProbe_WaitUntil_TimesOutWhenNeverReady()
    {
        int calls = 0;
        Stopwatch watch = Stopwatch.StartNew();
        bool ready = DriverProbe.WaitUntil(
            () =>
            {
                calls++;
                return false;
            },
            TimeSpan.FromMilliseconds(150),
            TimeSpan.FromMilliseconds(10));

        Check.True(!ready, "永远不就绪时应返回 false");
        Check.True(calls > 1, $"应反复探测，实际 {calls} 次");
        Check.True(watch.ElapsedMilliseconds >= 120, $"应等满超时，实际 {watch.ElapsedMilliseconds} ms");
    }

    [Test]
    public static void DriverProbe_WaitUntil_LogsOutcome()
    {
        List<string> lines = new();
        DriverProbe.WaitUntil(() => true, TimeSpan.FromSeconds(1), TimeSpan.FromMilliseconds(10), lines.Add);

        Check.True(lines.Count == 1, $"应只记录一条日志，实际 {lines.Count} 条");
        Check.True(lines[0].Contains("就绪"), "日志应说明驱动已就绪：" + lines[0]);
    }
}
