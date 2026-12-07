using FanControl.Domain;

namespace FanControl.Abstractions;

public interface IPowerLimitController
{
    Result<PowerLimitState> Read();

    Result<Unit> Apply(PowerLimit limit);
}
