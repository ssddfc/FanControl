namespace FanControl.Abstractions;

/// <summary>字节端口读写。EC 协议只依赖它，具体是 inpoutx64 还是 PawnIO 由上层装配。</summary>
public interface IPortIo
{
    Result<byte> ReadByte(ushort port);

    Result<Unit> WriteByte(ushort port, byte value);
}

/// <summary>时钟抽象：让超时逻辑可被假时钟驱动，测试无需真实等待。</summary>
public interface IClock
{
    DateTimeOffset Now { get; }

    void Sleep(TimeSpan duration);
}
