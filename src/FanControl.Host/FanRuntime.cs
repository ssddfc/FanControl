using FanControl.Abstractions;
using FanControl.Domain;
using FanControl.Drivers;
using FanControl.Drivers.Ec;
using FanControl.Engine;

namespace FanControl.Host;

/// <summary>
/// 唯一的“硬件组装”入口：温度源 + EC 端口 + 控制引擎。
/// CLI 与托盘都通过它启动，避免同一段组装逻辑复制多份。
/// Dispose 时 Engine 会先恢复自动，再释放驱动资源。
/// </summary>
public sealed class FanRuntime : IDisposable
{
    private readonly CpuTemperatureSource _temperature;
    private readonly InpOutClient _client;

    private FanRuntime(ControlEngine engine, CpuTemperatureSource temperature, InpOutClient client)
    {
        Engine = engine;
        _temperature = temperature;
        _client = client;
    }

    public ControlEngine Engine { get; }

    public SystemSnapshot Snapshot => Engine.Snapshot;

    public static Result<FanRuntime> Start(ITargetRpmSource target, ControlSettingsConfig settings, ILog? log = null)
    {
        Result<CpuTemperatureSource> temperature = CpuTemperatureSource.Create();
        if (!temperature.IsOk)
        {
            return Result<FanRuntime>.Fail(temperature.Error!);
        }

        Result<InpOutClient> client = InpOutClient.Open();
        if (!client.IsOk)
        {
            temperature.Value.Dispose();
            return Result<FanRuntime>.Fail(client.Error!);
        }

        SystemClock clock = new();
        EcFanReader fans = new(new InpOutPortIo(client.Value), clock);
        ControlEngine engine = new(
            temperature.Value,
            fans,
            clock,
            log ?? NullLog.Instance,
            TimeSpan.FromMilliseconds(settings.TickMs),
            target,
            settings.RampRpmPerSecond,
            settings.ToTuning());

        Result<Unit> started = engine.Start();
        if (!started.IsOk)
        {
            engine.Dispose();
            client.Value.Dispose();
            temperature.Value.Dispose();
            return Result<FanRuntime>.Fail(started.Error!);
        }

        return Result<FanRuntime>.Ok(new FanRuntime(engine, temperature.Value, client.Value));
    }

    public void Dispose()
    {
        Engine.Dispose();
        _temperature.Dispose();
        _client.Dispose();
    }
}
