using System.Diagnostics;
using FanControl.Abstractions;
using FanControl.Domain;
using FanControl.Drivers;
using FanControl.Drivers.Ec;
using FanControl.Drivers.Logging;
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
        if (!HardwareIdentity.IsSupported(out string model))
        {
            return Result<FanRuntime>.Fail(new AppError(
                ErrorCodes.Fc5014,
                ErrorSeverity.Fault,
                "不支持的机型：" + (model.Length == 0 ? "未知" : model),
                "仅支持 MECHREVO 星耀14 / P916F-PTL；开发调试可设 " + HardwareIdentity.OverrideVariable + "=1 强制放行。"));
        }

        Stopwatch watch = Stopwatch.StartNew();

        // 温度源（PawnIO）与 EC 端口（inpoutx64）互不依赖，冷启动并行打开，
        // 避免两次驱动服务等待串行叠加。
        Task<Result<CpuTemperatureSource>> temperatureTask = Task.Run(CpuTemperatureSource.Create);
        Task<Result<InpOutClient>> clientTask = Task.Run(InpOutClient.Open);
        Task.WaitAll(temperatureTask, clientTask);

        Result<CpuTemperatureSource> temperature = temperatureTask.Result;
        if (!temperature.IsOk)
        {
            return Result<FanRuntime>.Fail(temperature.Error!);
        }

        Result<InpOutClient> client = clientTask.Result;
        if (!client.IsOk)
        {
            temperature.Value.Dispose();
            return Result<FanRuntime>.Fail(client.Error!);
        }

        long openMs = watch.ElapsedMilliseconds;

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
        FileLog.Info("startup", $"phase open={openMs}ms engine={watch.ElapsedMilliseconds - openMs}ms");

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
