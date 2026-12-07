using FanControl.Abstractions;
using FanControl.Domain;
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
        Check.Equal(0, fans.Targets.Count, "只读模式不应写目标转速");
    }

    [Test]
    public static void Engine_ControlMode_AppliesClampedCurve()
    {
        FakeTemperatureSource temperature = new() { Fallback = new Temperature(70) };
        FakeFanController fans = new();
        FanCurve curve = Curve((40, 1000), (60, 3000), (80, 5000));
        ControlEngine engine = new(temperature, fans, new FakeClock(), null, null, curve);

        SystemSnapshot snapshot = engine.Tick();

        Check.Equal(2, fans.Targets.Count, "两路都应写入");
        Check.Equal(4000, fans.Targets[0].Rpm, "70 °C 插值 4000");
        Check.Equal(4000, fans.Targets[1].Rpm, "风扇 1 同样");
        Check.Equal(4000, snapshot.TargetFan0Rpm ?? -1, "快照记录目标");
    }

    [Test]
    public static void Engine_ControlMode_ClampsToMeasuredPeak()
    {
        FakeTemperatureSource temperature = new() { Fallback = new Temperature(100) };
        FakeFanController fans = new();
        FanCurve curve = Curve((40, 1000), (100, 9000));
        ControlEngine engine = new(temperature, fans, new FakeClock(), null, null, curve);

        engine.Tick();

        Check.Equal(FanLimits.MaxFan0Rpm, fans.Targets[0].Rpm, "风扇 0 不得超过 7163");
        Check.Equal(FanLimits.MaxFan1Rpm, fans.Targets[1].Rpm, "风扇 1 不得超过 6933");
    }

    [Test]
    public static void Engine_ControlMode_RestoresAutoOnWriteFailure()
    {
        FakeTemperatureSource temperature = new() { Fallback = new Temperature(70) };
        FakeFanController fans = new() { SetTargetSucceeds = false };
        FanCurve curve = Curve((40, 1000), (80, 5000));
        ControlEngine engine = new(temperature, fans, new FakeClock(), null, null, curve);

        SystemSnapshot snapshot = engine.Tick();

        Check.Equal(EngineState.SafeMode, snapshot.State, "写入失败进入安全模式");
        Check.Equal(1, fans.RestoreCalls, "应恢复自动一次");
        Check.True(snapshot.TargetFan0Rpm is null, "失败后不再报告目标");
    }

    [Test]
    public static void Engine_ControlMode_SmoothsTemperature()
    {
        FakeTemperatureSource temperature = new() { Fallback = new Temperature(70) };
        FakeFanController fans = new();
        FanCurve curve = Curve((40, 1000), (70, 5500));
        ControlEngine engine = new(temperature, fans, new FakeClock(), null, null, curve, 100_000);

        engine.Tick();
        temperature.Fallback = new Temperature(50);
        engine.Tick();

        // 平滑温度 = 70 + 0.2 × (50 − 70) = 66 → 曲线 4900，而不是瞬时 50 °C 的 2500
        Check.Equal(4900, fans.Targets[^1].Rpm, "应使用平滑温度");
    }

    [Test]
    public static void Engine_ControlMode_IgnoresSmallTargetChange()
    {
        FakeTemperatureSource temperature = new() { Fallback = new Temperature(70) };
        FakeFanController fans = new();
        FanCurve curve = Curve((40, 1000), (80, 5000));
        ControlEngine engine = new(temperature, fans, new FakeClock(), null, null, curve, 100_000);

        engine.Tick();
        Check.Equal(2, fans.Targets.Count, "第一拍写入两路");

        temperature.Fallback = new Temperature(71);
        engine.Tick();
        Check.Equal(2, fans.Targets.Count, "变化 100 RPM 小于 150 迟滞，不应重写");
    }

    [Test]
    public static void Engine_ControlMode_ClampsToMinimum1000()
    {
        FakeTemperatureSource temperature = new() { Fallback = new Temperature(45) };
        FakeFanController fans = new();
        FanCurve curve = Curve((40, 200), (80, 500));
        ControlEngine engine = new(temperature, fans, new FakeClock(), null, null, curve, 100_000);

        engine.Tick();

        Check.Equal(FanLimits.MinControlRpm, fans.Targets[0].Rpm, "控制下限 1000 RPM");
    }

    [Test]
    public static void Engine_ControlMode_UsesTuningMinimum()
    {
        FakeTemperatureSource temperature = new() { Fallback = new Temperature(45) };
        FakeFanController fans = new();
        FanCurve curve = Curve((40, 500), (80, 500));
        ControlTuning tuning = new(MinRpm: 2000);
        ControlEngine engine = new(temperature, fans, new FakeClock(), null, null, curve, 100_000, tuning);

        engine.Tick();

        Check.Equal(2000, fans.Targets[0].Rpm, "调参下限 2000 生效");
    }

    [Test]
    public static void Engine_FixedTarget_AppliesConstantRpm()
    {
        FakeTemperatureSource temperature = new() { Fallback = new Temperature(45) };
        FakeFanController fans = new();
        ControlEngine engine = new(
            temperature, fans, new FakeClock(), null, null, new FixedRpmTarget(2500), 100_000);

        SystemSnapshot snapshot = engine.Tick();

        Check.Equal(2, fans.Targets.Count, "两路都应写入");
        Check.Equal(2500, fans.Targets[0].Rpm, "风扇 0 固定 2500");
        Check.Equal(2500, fans.Targets[1].Rpm, "风扇 1 固定 2500");
        Check.Equal(2500, snapshot.TargetFan0Rpm ?? -1, "快照记录目标");

        temperature.Fallback = new Temperature(95);
        engine.Tick();
        Check.Equal(2, fans.Targets.Count, "温度变化但目标未变，不应重写");
    }

    [Test]
    public static void Engine_FixedTarget_ClampsToMinimum()
    {
        FakeTemperatureSource temperature = new() { Fallback = new Temperature(50) };
        FakeFanController fans = new();
        ControlEngine engine = new(
            temperature, fans, new FakeClock(), null, null, new FixedRpmTarget(300), 100_000);

        engine.Tick();

        Check.Equal(FanLimits.MinControlRpm, fans.Targets[0].Rpm, "低于控制下限应 clamp 到 1000");
    }

    private static FanCurve Curve(params (double Celsius, int Rpm)[] points)
    {
        bool ok = FanCurve.TryCreate(
            points.Select(p => new FanCurvePoint(p.Celsius, p.Rpm)),
            out FanCurve? curve,
            out string? error);
        Check.True(ok, error ?? "曲线构造失败");
        return curve!;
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
