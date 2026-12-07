using FanControl.Abstractions;

namespace FanControl.Tests;

public sealed class FakeTemperatureSource : ITemperatureSource
{
    public Queue<Result<Temperature>> Results { get; } = new();

    public Temperature Fallback { get; set; } = new(50);

    public int Reads { get; private set; }

    public string Name => "fake-temp";

    public Result<Temperature> Read()
    {
        Reads++;
        return Results.Count > 0 ? Results.Dequeue() : Result<Temperature>.Ok(Fallback);
    }
}

public sealed class FakeFanController : IFanController
{
    public Queue<Result<FanState>> Results { get; } = new();

    public FanState Fallback { get; set; } = new(600, 700, 3);

    public bool InitializeSucceeds { get; set; } = true;

    public bool SetTargetSucceeds { get; set; } = true;

    public int InitializeCalls { get; private set; }

    public int RestoreCalls { get; private set; }

    public List<(int Fan, int Rpm)> Targets { get; } = new();

    public Result<Unit> Initialize()
    {
        InitializeCalls++;
        return InitializeSucceeds
            ? Result<Unit>.Ok(Unit.Value)
            : Result<Unit>.Fail(new AppError("FC-2002", ErrorSeverity.Fault, "模拟初始化失败"));
    }

    public Result<FanState> Read() =>
        Results.Count > 0 ? Results.Dequeue() : Result<FanState>.Ok(Fallback);

    public Result<Unit> SetTargetRpm(int fan, int rpm)
    {
        Targets.Add((fan, rpm));
        return SetTargetSucceeds
            ? Result<Unit>.Ok(Unit.Value)
            : Result<Unit>.Fail(new AppError("FC-2002", ErrorSeverity.Fault, "模拟写目标失败"));
    }

    public Result<Unit> RestoreAuto()
    {
        RestoreCalls++;
        return Result<Unit>.Ok(Unit.Value);
    }
}
