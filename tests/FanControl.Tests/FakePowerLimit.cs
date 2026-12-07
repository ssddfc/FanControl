using FanControl.Abstractions;
using FanControl.Domain;

namespace FanControl.Tests;

/// <summary>假 PL 控制器：可脚本化读失败、写失败与“写完仍被改回”。</summary>
public sealed class FakePowerLimit : IPowerLimitController
{
    public PowerLimitState State { get; set; } = new(30, 38, 8);

    public bool ReadSucceeds { get; set; } = true;

    public bool ApplySucceeds { get; set; } = true;

    /// <summary>true 时 Apply 不改变 State，模拟固件或别的程序立刻改回。</summary>
    public bool IgnoreApply { get; set; }

    public int Reads { get; private set; }

    public List<PowerLimit> Applied { get; } = new();

    public Result<PowerLimitState> Read()
    {
        Reads++;
        return ReadSucceeds
            ? Result<PowerLimitState>.Ok(State)
            : Result<PowerLimitState>.Fail(
                new AppError("FC-3001", ErrorSeverity.Fault, "模拟读 PL 失败"));
    }

    public Result<Unit> Apply(PowerLimit limit)
    {
        if (!ApplySucceeds)
        {
            return Result<Unit>.Fail(
                new AppError("FC-5004", ErrorSeverity.Fault, "模拟写 PL 失败"));
        }

        Applied.Add(limit);
        if (!IgnoreApply)
        {
            State = new PowerLimitState(limit.Pl1Watts, limit.Pl2Watts, limit.DurationSeconds);
        }

        return Result<Unit>.Ok(Unit.Value);
    }
}
