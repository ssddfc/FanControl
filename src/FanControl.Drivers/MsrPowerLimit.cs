using FanControl.Abstractions;
using FanControl.Domain;
using FanControl.Drivers.PawnIo;

namespace FanControl.Drivers;

/// <summary>通过 PawnIO IntelMSR 读写 MSR 0x610（PL1/PL2/时间窗）。</summary>
public sealed class MsrPowerLimit : IPowerLimitController, IDisposable
{
    private const uint MsrPkgPowerLimit = 0x610;

    private readonly PawnIoModule _module;

    private MsrPowerLimit(PawnIoModule module) => _module = module;

    public static Result<MsrPowerLimit> Create()
    {
        Result<PawnIoModule> module = PawnIoModule.Open(PawnIoModuleFiles.IntelMsr);
        return module.IsOk
            ? Result<MsrPowerLimit>.Ok(new MsrPowerLimit(module.Value))
            : Result<MsrPowerLimit>.Fail(module.Error!);
    }

    public Result<PowerLimitState> Read()
    {
        Result<ulong> value = _module.ReadMsr(MsrPkgPowerLimit);
        return value.IsOk
            ? Result<PowerLimitState>.Ok(PowerLimitMsr.Decode(value.Value))
            : Result<PowerLimitState>.Fail(value.Error!);
    }

    public Result<Unit> Apply(PowerLimit limit)
    {
        if (!PowerLimitRules.TryValidate(limit, out string? error))
        {
            return Result<Unit>.Fail(new AppError(ErrorCodes.Fc3002, ErrorSeverity.Rejected, "PL 参数非法", error));
        }

        Result<ulong> old = _module.ReadMsr(MsrPkgPowerLimit);
        if (!old.IsOk)
        {
            return Result<Unit>.Fail(old.Error!);
        }

        ulong next = PowerLimitMsr.Compose(old.Value, limit);
        Result<Unit> write = _module.WriteMsr(MsrPkgPowerLimit, next);
        return write.IsOk ? Result<Unit>.Ok(Unit.Value) : Result<Unit>.Fail(write.Error!);
    }

    public void Dispose() => _module.Dispose();
}
