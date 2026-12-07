using FanControl.Abstractions;
using FanControl.Domain;
using FanControl.Drivers.PawnIo;

namespace FanControl.Drivers;

/// <summary>CPU 封装温度来源（PawnIO IntelMSR，读 0x1B1 / 0x1A2）。</summary>
public sealed class CpuTemperatureSource : ITemperatureSource, IDisposable
{
    private readonly PawnIoModule _module;

    private CpuTemperatureSource(PawnIoModule module) => _module = module;

    public string Name => "CPU Package (MSR 0x1B1)";

    public static Result<CpuTemperatureSource> Create()
    {
        Result<PawnIoModule> module = PawnIoModule.Open(PawnIoModuleFiles.IntelMsr);
        return module.IsOk
            ? Result<CpuTemperatureSource>.Ok(new CpuTemperatureSource(module.Value))
            : Result<CpuTemperatureSource>.Fail(module.Error!);
    }

    public Result<Temperature> Read()
    {
        Result<ulong> therm = _module.ReadMsr(0x1B1);
        if (!therm.IsOk)
        {
            return Result<Temperature>.Fail(therm.Error!);
        }

        Result<ulong> target = _module.ReadMsr(0x1A2);
        if (!target.IsOk)
        {
            return Result<Temperature>.Fail(target.Error!);
        }

        double? celsius = CpuTemperature.FromMsr(therm.Value, target.Value);
        return celsius is null
            ? Result<Temperature>.Fail(new AppError(ErrorCodes.Fc2003, ErrorSeverity.Warning, "CPU 温度读数超出合理范围"))
            : Result<Temperature>.Ok(new Temperature(celsius.Value));
    }

    public void Dispose() => _module.Dispose();
}
