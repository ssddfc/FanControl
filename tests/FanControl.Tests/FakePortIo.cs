using FanControl.Abstractions;

namespace FanControl.Tests;

/// <summary>模拟 EC 的端口状态机：命令写到 0x6C，参数写到 0x68，响应通过队列脚本化。</summary>
public sealed class FakePortIo : IPortIo
{
    private readonly Dictionary<(byte Command, byte Parameter), Queue<byte>> _responses = new();

    public byte Status { get; set; }

    public byte Data { get; set; }

    public byte PendingCommand { get; private set; }

    public bool AlwaysBusy { get; set; }

    public List<(byte Command, byte Parameter)> Transactions { get; } = new();

    public void Respond(byte command, byte parameter, params byte[] values)
    {
        if (!_responses.TryGetValue((command, parameter), out Queue<byte>? queue))
        {
            queue = new Queue<byte>();
            _responses[(command, parameter)] = queue;
        }

        foreach (byte value in values)
        {
            queue.Enqueue(value);
        }
    }

    public Result<byte> ReadByte(ushort port)
    {
        if (port == 0x6C)
        {
            return Result<byte>.Ok(AlwaysBusy ? (byte)0x02 : Status);
        }

        if (port == 0x68)
        {
            Status &= 0xFE;
            return Result<byte>.Ok(Data);
        }

        return Result<byte>.Fail(new AppError("FC-9001", ErrorSeverity.Fault, $"意外端口 0x{port:X}"));
    }

    public Result<Unit> WriteByte(ushort port, byte value)
    {
        if (port == 0x6C)
        {
            PendingCommand = value;
            return Result<Unit>.Ok(Unit.Value);
        }

        if (port == 0x68)
        {
            Transactions.Add((PendingCommand, value));

            if (_responses.TryGetValue((PendingCommand, value), out Queue<byte>? queue) && queue.Count > 0)
            {
                Data = queue.Dequeue();
                Status |= 0x01;
            }
            else
            {
                Data = 0;
                Status &= 0xFE;
            }

            return Result<Unit>.Ok(Unit.Value);
        }

        return Result<Unit>.Fail(new AppError("FC-9001", ErrorSeverity.Fault, $"意外端口 0x{port:X}"));
    }
}

/// <summary>假时钟：Sleep 只推进时间，不真正等待。</summary>
public sealed class FakeClock : IClock
{
    public DateTimeOffset Now { get; private set; } = new(2026, 12, 8, 0, 0, 0, TimeSpan.Zero);

    public void Sleep(TimeSpan duration) => Now += duration;
}
