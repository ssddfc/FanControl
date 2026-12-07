using FanControl.Abstractions;

namespace FanControl.Drivers;

/// <summary>把 inpoutx64 适配成 IPortIo。</summary>
public sealed class InpOutPortIo : IPortIo
{
    private readonly InpOutClient _client;

    public InpOutPortIo(InpOutClient client) => _client = client;

    public Result<byte> ReadByte(ushort port) => _client.ReadByte(port);

    public Result<Unit> WriteByte(ushort port, byte value) => _client.WriteByte(port, value);
}

/// <summary>真实时钟。</summary>
public sealed class SystemClock : IClock
{
    public DateTimeOffset Now => DateTimeOffset.UtcNow;

    public void Sleep(TimeSpan duration) => Thread.Sleep(duration);
}
