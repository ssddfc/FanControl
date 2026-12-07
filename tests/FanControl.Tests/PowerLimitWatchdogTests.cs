using FanControl.Abstractions;
using FanControl.Domain;
using FanControl.Engine;

namespace FanControl.Tests;

public static class PowerLimitWatchdogTests
{
    private static PowerLimit Desired => new(30, 38, 8);

    [Test]
    public static void Watchdog_WithinTolerance_DoesNotRewrite()
    {
        FakePowerLimit power = new() { State = new(30.25, 38.0, 8) };
        PowerLimitWatchdog watchdog = new(power, new FakeClock());

        Check.True(watchdog.Configure(Desired).IsOk, "配置应成功");
        watchdog.Tick();

        Check.Equal(0, power.Applied.Count, "容差内不应重写");
        Check.Equal(0, watchdog.Status.RewriteCount, "重写计数");
        Check.True(watchdog.Status.Enabled, "仍在监视");
        Check.True(
            watchdog.Status.Message?.Contains("正常", StringComparison.Ordinal) == true,
            "状态应显示正常：" + watchdog.Status.Message);
    }

    [Test]
    public static void Watchdog_Drift_RewritesDesiredValues()
    {
        FakePowerLimit power = new() { State = new(20, 30, 8) };
        PowerLimitWatchdog watchdog = new(power, new FakeClock());
        watchdog.Configure(Desired);

        watchdog.Tick();

        Check.Equal(1, power.Applied.Count, "漂移应重写一次");
        Check.Close(30, power.Applied[0].Pl1Watts, 0.001, "重写 PL1");
        Check.Close(38, power.Applied[0].Pl2Watts, 0.001, "重写 PL2");
        Check.Equal(1, watchdog.Status.DriftCount, "漂移计数");
        Check.Equal(1, watchdog.Status.RewriteCount, "重写计数");
        Check.Close(30, watchdog.Status.Pl1Watts ?? -1, 0.001, "状态记录实测值");
    }

    [Test]
    public static void Watchdog_ReadFailureStopsAfterThreeAttempts()
    {
        FakePowerLimit power = new() { ReadSucceeds = false };
        PowerLimitWatchdog watchdog = new(power, new FakeClock());
        watchdog.Configure(Desired);

        for (int i = 0; i < 3; i++)
        {
            watchdog.Tick();
        }

        Check.True(!watchdog.Status.Enabled, "连续读失败应停止看门狗");
        Check.True(watchdog.Desired is null, "停止后不应保留目标值");
        Check.True(
            watchdog.Status.Message?.Contains("连续 3 次失败", StringComparison.Ordinal) == true,
            "停止原因：" + watchdog.Status.Message);
    }

    [Test]
    public static void Watchdog_WriteFailureStopsAfterThreeAttempts()
    {
        FakePowerLimit power = new() { State = new(20, 30, 8), ApplySucceeds = false };
        PowerLimitWatchdog watchdog = new(power, new FakeClock());
        watchdog.Configure(Desired);

        for (int i = 0; i < 3; i++)
        {
            watchdog.Tick();
        }

        Check.Equal(0, power.Applied.Count, "写失败不应记录成功写入");
        Check.True(!watchdog.Status.Enabled, "连续写失败应停止");
    }

    [Test]
    public static void Watchdog_StopsWhenFirmwareKeepsReverting()
    {
        FakePowerLimit power = new() { State = new(20, 30, 8), IgnoreApply = true };
        PowerLimitWatchdog watchdog = new(power, new FakeClock());
        watchdog.Configure(Desired);

        for (int i = 0; i < 5; i++)
        {
            watchdog.Tick();
        }

        Check.Equal(5, power.Applied.Count, "每次检查都重写");
        Check.True(!watchdog.Status.Enabled, "连续被改回应停止，避免无限对写");
        Check.True(
            watchdog.Status.Message?.Contains("被改回", StringComparison.Ordinal) == true,
            "停止原因：" + watchdog.Status.Message);
    }

    [Test]
    public static void Watchdog_CounterResetsWhenBackToNormal()
    {
        FakePowerLimit power = new() { State = new(20, 30, 8) };
        PowerLimitWatchdog watchdog = new(power, new FakeClock());
        watchdog.Configure(Desired);

        watchdog.Tick();
        watchdog.Tick();
        power.State = new(20, 30, 8);
        watchdog.Tick();

        Check.Equal(2, watchdog.Status.RewriteCount, "累计重写 2 次");
        Check.True(watchdog.Status.Enabled, "未达到停止条件");
    }

    [Test]
    public static void Watchdog_ConfigureRejectsInvalidLimit()
    {
        PowerLimitWatchdog watchdog = new(new FakePowerLimit(), new FakeClock());

        Result<Unit> result = watchdog.Configure(new PowerLimit(40, 45, 8));

        Check.True(!result.IsOk, "非法 PL 应被拒绝");
        Check.Equal(ErrorCodes.Fc3002, result.Error!.Code, "错误码");
        Check.True(!watchdog.Status.Enabled, "拒绝后不应进入监视");
    }

    [Test]
    public static void Watchdog_StopDisablesStatus()
    {
        PowerLimitWatchdog watchdog = new(new FakePowerLimit(), new FakeClock());
        watchdog.Configure(Desired);

        watchdog.Stop();

        Check.True(!watchdog.Status.Enabled, "停止后 Enabled=false");
        Check.True(watchdog.Desired is null, "停止后清空目标");
        Check.True(
            watchdog.Status.Message?.Contains("解除", StringComparison.Ordinal) == true,
            "提示解除锁定：" + watchdog.Status.Message);
    }

    [Test]
    public static void Watchdog_DefaultIntervalIsTenSeconds()
    {
        Check.Equal(10.0, PowerLimitWatchdog.DefaultInterval.TotalSeconds, "默认检查周期");
        Check.Equal(0.5, PowerLimitWatchdog.DefaultToleranceWatts, "默认容差");
    }

    [Test]
    public static void Watchdog_StartAndStop_RunsWorkerThread()
    {
        FakePowerLimit power = new();
        PowerLimitWatchdog watchdog = new(power, new FakeClock(), null, TimeSpan.FromMilliseconds(10));

        Check.True(watchdog.Start(Desired).IsOk, "启动应成功");
        Thread.Sleep(40);
        watchdog.Stop();

        Check.True(!watchdog.Status.Enabled, "停止后 Enabled=false");
        Check.True(power.Reads >= 1, "后台线程应至少检查一次");
    }

    [Test]
    public static void Watchdog_AutoStopOnWorkerThread_DoesNotCrash()
    {
        FakePowerLimit power = new() { ReadSucceeds = false };
        PowerLimitWatchdog watchdog = new(power, new FakeClock(), null, TimeSpan.FromMilliseconds(10));

        Check.True(watchdog.Start(Desired).IsOk, "启动应成功");
        for (int i = 0; i < 100 && watchdog.Status.Enabled; i++)
        {
            Thread.Sleep(10);
        }

        Check.True(!watchdog.Status.Enabled, "连续读失败后应自行停止");
        watchdog.Stop();
        Check.True(!watchdog.Status.Enabled, "重复停止应安全");
    }
}
