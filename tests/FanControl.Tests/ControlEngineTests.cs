using FanControl.Abstractions;
using FanControl.Engine;

namespace FanControl.Tests;

public static class ControlEngineTests
{
    private static ControlEngine Create(FakeTemperatureSource temperature, FakeFanController fans) =>
        new(temperature, fans, new FakeClock());

    [Test]
    public static void Engine_Tick_PublishesValues()
    {
        FakeTemperatureSource temperature = new() { Fallback = new Temperature(55) };
        FakeFanController fans = new() { Fallback = new FanState(600, 700, 3) };
        ControlEngine engine = Create(temperature, fans);

        SystemSnapshot snapshot = engine.Tick();

        Check.Close(55.0, snapshot.CpuCelsius ?? double.NaN, 0.001, "温度");
        Check.Equal(600, snapshot.Fan0Rpm ?? -1, "风扇 0 转速");
        Check.Equal(700, snapshot.Fan1Rpm ?? -1, "风扇 1 转速");
        Check.Equal((byte)3, snapshot.EcMode ?? 0, "EC 模式");
        Check.Equal(EngineState.Monitoring, snapshot.State, "状态");
    }

    [Test]
    public static void Engine_DegradesAfterThreeFailures()
    {
        FakeTemperatureSource temperature = new();
        for (int i = 0; i < 3; i++)
        {
            temperature.Results.Enqueue(
                Result<Temperature>.Fail(new AppError("FC-2003", ErrorSeverity.Warning, "模拟读温度失败")));
        }

        ControlEngine engine = Create(temperature, new FakeFanController());

        Check.Equal(EngineState.Monitoring, engine.Tick().State, "第 1 次失败不降级");
        Check.Equal(EngineState.Monitoring, engine.Tick().State, "第 2 次失败不降级");
        Check.Equal(EngineState.Degraded, engine.Tick().State, "第 3 次失败应降级");
    }

    [Test]
    public static void Engine_SafeModeAfterTenFailures()
    {
        FakeTemperatureSource temperature = new();
        for (int i = 0; i < 10; i++)
        {
            temperature.Results.Enqueue(
                Result<Temperature>.Fail(new AppError("FC-2003", ErrorSeverity.Warning, "模拟读温度失败")));
        }

        ControlEngine engine = Create(temperature, new FakeFanController());
        SystemSnapshot snapshot = engine.Tick();
        for (int i = 1; i < 10; i++)
        {
            snapshot = engine.Tick();
        }

        Check.Equal(EngineState.SafeMode, snapshot.State, "第 10 次失败应进入安全模式");
    }

    [Test]
    public static void Engine_KeepsLastTemperatureWhenReadFails()
    {
        FakeTemperatureSource temperature = new() { Fallback = new Temperature(55) };
        ControlEngine engine = Create(temperature, new FakeFanController());

        engine.Tick();
        temperature.Results.Enqueue(
            Result<Temperature>.Fail(new AppError("FC-2003", ErrorSeverity.Warning, "模拟读温度失败")));
        SystemSnapshot snapshot = engine.Tick();

        Check.Close(55.0, snapshot.CpuCelsius ?? double.NaN, 0.001, "失败时保留上次温度");
    }

    [Test]
    public static void Engine_StartCallsInitialize()
    {
        FakeFanController fans = new();
        ControlEngine engine = Create(new FakeTemperatureSource(), fans);

        Check.True(engine.Start().IsOk, "启动应成功");
        engine.Stop();

        Check.Equal(1, fans.InitializeCalls, "启动时初始化一次");
    }

    [Test]
    public static void Engine_StartFailsWhenInitializeFails()
    {
        FakeFanController fans = new() { InitializeSucceeds = false };
        ControlEngine engine = Create(new FakeTemperatureSource(), fans);

        Result<Unit> result = engine.Start();

        Check.True(!result.IsOk, "初始化失败应返回错误");
        Check.Equal(EngineState.SafeMode, engine.Snapshot.State, "失败后进入安全模式");
    }

    [Test]
    public static void Engine_StopSetsStopped()
    {
        ControlEngine engine = Create(new FakeTemperatureSource(), new FakeFanController());
        engine.Start();
        engine.Stop();

        Check.Equal(EngineState.Stopped, engine.Snapshot.State, "停止后状态为 Stopped");
    }
}
