using FanControl.Abstractions;
using FanControl.Domain;
using FanControl.Drivers.PawnIo;

namespace FanControl.Drivers;

/// <summary>MSR 0x610 解码结果。</summary>
public readonly record struct PowerLimitState(double Pl1Watts, double Pl2Watts, double DurationSeconds);

/// <summary>MSR 遥测：RAPL 封装功耗、CPU 温度、PL1/PL2。全部只读。</summary>
public sealed class MsrTelemetry : IDisposable
{
    private readonly PawnIoModule _module;
    private readonly IClock _clock;

    private double _energyUnit = 1.0 / (1 << 16);
    private ulong _lastEnergy;
    private DateTimeOffset _lastSample;
    private bool _raplReady;
    private double _lastWatts = -1;

    private MsrTelemetry(PawnIoModule module, IClock clock)
    {
        _module = module;
        _clock = clock;
    }

    public static Result<MsrTelemetry> Create(IClock clock)
    {
        Result<PawnIoModule> module = PawnIoModule.Open(PawnIoModuleFiles.IntelMsr);
        return module.IsOk
            ? Result<MsrTelemetry>.Ok(new MsrTelemetry(module.Value, clock))
            : Result<MsrTelemetry>.Fail(module.Error!);
    }

    /// <summary>返回封装功耗（W）；首次调用或间隔过短时返回 -1（表示本次无有效值）。</summary>
    public Result<double> ReadPackagePowerWatts()
    {
        Result<ulong> energy = _module.ReadMsr(0x611);
        if (!energy.IsOk)
        {
            return Result<double>.Fail(energy.Error!);
        }

        DateTimeOffset now = _clock.Now;
        if (!_raplReady)
        {
            InitRapl(energy.Value, now);
            return Result<double>.Ok(-1);
        }

        double dt = (now - _lastSample).TotalSeconds;
        ulong current = energy.Value & 0xFFFFFFFFUL;
        if (dt < 0.2)
        {
            _lastEnergy = current;
            _lastSample = now;
            return Result<double>.Ok(-1);
        }

        uint delta = (uint)(current - (_lastEnergy & 0xFFFFFFFFUL));
        _lastEnergy = current;
        _lastSample = now;

        double watts = delta * _energyUnit / dt;
        _lastWatts = watts is <= 0.01 or > 250 ? -1 : watts;
        return Result<double>.Ok(_lastWatts);
    }

    public Result<double> ReadCpuCelsius()
    {
        Result<ulong> therm = _module.ReadMsr(0x1B1);
        if (!therm.IsOk)
        {
            return Result<double>.Fail(therm.Error!);
        }

        Result<ulong> target = _module.ReadMsr(0x1A2);
        if (!target.IsOk)
        {
            return Result<double>.Fail(target.Error!);
        }

        double? celsius = CpuTemperature.FromMsr(therm.Value, target.Value);
        return celsius is null
            ? Result<double>.Fail(new AppError("FC-2003", ErrorSeverity.Warning, "CPU 温度读数超出合理范围"))
            : Result<double>.Ok(celsius.Value);
    }

    public Result<PowerLimitState> ReadPowerLimits()
    {
        Result<ulong> value = _module.ReadMsr(0x610);
        if (!value.IsOk)
        {
            return Result<PowerLimitState>.Fail(value.Error!);
        }

        double pl1 = (value.Value & 0x7FFFUL) / 8.0;
        double pl2 = ((value.Value >> 32) & 0x7FFFUL) / 8.0;
        int exponent = (int)((value.Value >> 49) & 0x1FUL);
        double duration = Math.Pow(2.0, exponent) / 1024.0;
        return Result<PowerLimitState>.Ok(new PowerLimitState(pl1, pl2, duration));
    }

    public void Dispose() => _module.Dispose();

    private void InitRapl(ulong energy, DateTimeOffset now)
    {
        Result<ulong> units = _module.ReadMsr(0x606);
        int n = units.IsOk ? (int)((units.Value >> 8) & 0x1FUL) : 16;
        if (n is < 1 or > 30)
        {
            n = 16;
        }

        _energyUnit = 1.0 / (1 << n);
        _lastEnergy = energy & 0xFFFFFFFFUL;
        _lastSample = now;
        _raplReady = true;
    }
}
