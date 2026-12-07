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

    public int InitializeCalls { get; private set; }

    public Result<Unit> Initialize()
    {
        InitializeCalls++;
        return InitializeSucceeds
            ? Result<Unit>.Ok(Unit.Value)
            : Result<Unit>.Fail(new AppError("FC-2002", ErrorSeverity.Fault, "模拟初始化失败"));
    }

    public Result<FanState> Read() =>
        Results.Count > 0 ? Results.Dequeue() : Result<FanState>.Ok(Fallback);
}
