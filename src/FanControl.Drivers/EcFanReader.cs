using FanControl.Abstractions;
using FanControl.Drivers.Ec;

namespace FanControl.Drivers;

/// <summary>EC 风扇只读来源：模式 + 双风扇转速。</summary>
public sealed class EcFanReader : IFanController
{
    private readonly EcController _ec;

    public EcFanReader(IPortIo io, IClock clock) => _ec = new EcController(io, clock);

    public Result<Unit> Initialize() => _ec.Initialize();

    public Result<FanState> Read()
    {
        Result<byte> mode = _ec.ReadMode();
        if (!mode.IsOk)
        {
            return Result<FanState>.Fail(mode.Error!);
        }

        Result<int> fan0 = _ec.ReadRpm(0);
        if (!fan0.IsOk)
        {
            return Result<FanState>.Fail(fan0.Error!);
        }

        Result<int> fan1 = _ec.ReadRpm(1);
        if (!fan1.IsOk)
        {
            return Result<FanState>.Fail(fan1.Error!);
        }

        return Result<FanState>.Ok(new FanState(fan0.Value, fan1.Value, mode.Value));
    }

    public Result<Unit> SetTargetRpm(int fan, int rpm) => _ec.SetTargetRpm(fan, rpm);

    public Result<Unit> RestoreAuto() => _ec.RestoreAuto();
}
