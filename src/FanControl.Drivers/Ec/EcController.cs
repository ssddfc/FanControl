using FanControl.Abstractions;
using FanControl.Domain;

namespace FanControl.Drivers.Ec;

/// <summary>
/// ITE PM2 EC 协议（风扇）。端口 0x68 数据、0x6C 命令/状态。
/// 只做协议，不关心端口从哪来（IPortIo）也不关心时间（IClock），因此可完全单测。
/// 命令表见 docs/HARDWARE.md §3。
/// </summary>
public sealed class EcController
{
    public const ushort DataPort = 0x68;
    public const ushort CommandPort = 0x6C;

    private const byte StatusIbf = 0x02;
    private const byte StatusObf = 0x01;

    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(1);
    private static readonly TimeSpan SyncInterval = TimeSpan.FromMilliseconds(5);

    private readonly IPortIo _io;
    private readonly IClock _clock;

    public EcController(IPortIo io, IClock clock)
    {
        _io = io;
        _clock = clock;
    }

    /// <summary>
    /// 初始化：等待 IBF 清零；若存在上一客户端残留的输出字节（OBF 置位），消费一次。
    /// 旧版/参考实现都踩过这个坑（PITFALLS P-04）。
    /// </summary>
    public Result<Unit> Initialize()
    {
        Result<byte> status = ReadStatus();
        if (!status.IsOk)
        {
            return Result<Unit>.Fail(status.Error!);
        }

        DateTimeOffset start = _clock.Now;
        while ((status.Value & StatusIbf) != 0)
        {
            if (_clock.Now - start > Timeout)
            {
                return Result<Unit>.Fail(Error(ErrorCodes.Fc2002, "EC 输入忙，初始化超时"));
            }

            _clock.Sleep(SyncInterval);
            status = ReadStatus();
            if (!status.IsOk)
            {
                return Result<Unit>.Fail(status.Error!);
            }
        }

        if ((status.Value & StatusObf) == 0)
        {
            return Result<Unit>.Ok(Unit.Value);
        }

        for (int i = 0; i < 20; i++)
        {
            _clock.Sleep(SyncInterval);
            status = ReadStatus();
            if (!status.IsOk)
            {
                return Result<Unit>.Fail(status.Error!);
            }

            if ((status.Value & StatusIbf) != 0)
            {
                return Result<Unit>.Fail(Error(ErrorCodes.Fc2001, "EC 初始化时出现输入活动"));
            }

            if ((status.Value & StatusObf) == 0)
            {
                return Result<Unit>.Ok(Unit.Value);
            }
        }

        Result<byte> stale = _io.ReadByte(DataPort);
        if (!stale.IsOk)
        {
            return Result<Unit>.Fail(stale.Error!);
        }

        for (int i = 0; i < 4; i++)
        {
            _clock.Sleep(SyncInterval);
            status = ReadStatus();
            if (!status.IsOk)
            {
                return Result<Unit>.Fail(status.Error!);
            }

            if ((status.Value & (StatusIbf | StatusObf)) != 0)
            {
                return Result<Unit>.Fail(Error(ErrorCodes.Fc2001, "EC 未回到空闲状态"));
            }
        }

        return Result<Unit>.Ok(Unit.Value);
    }

    public Result<byte> ReadMode() => Exchange(0xE7, 0x11, expectsResponse: true);

    public Result<byte> ReadCustomCurveFlag() => Exchange(0xD5, 0x12, expectsResponse: true);

    /// <summary>读风扇转速（0/1）。高低高一致性读，最多重试 3 次。</summary>
    public Result<int> ReadRpm(int fan)
    {
        if (fan is not (0 or 1))
        {
            return Result<int>.Fail(Error(ErrorCodes.Fc2005, "风扇编号必须是 0 或 1", ErrorSeverity.Rejected));
        }

        byte lowCommand = fan == 0 ? (byte)0x18 : (byte)0x16;
        byte highCommand = fan == 0 ? (byte)0x19 : (byte)0x17;
        int? approximate = null;

        for (int attempt = 0; attempt < 3; attempt++)
        {
            Result<byte> before = Exchange(0xD5, highCommand, true);
            if (!before.IsOk)
            {
                return Result<int>.Fail(before.Error!);
            }

            Result<byte> low = Exchange(0xD5, lowCommand, true);
            if (!low.IsOk)
            {
                return Result<int>.Fail(low.Error!);
            }

            Result<byte> after = Exchange(0xD5, highCommand, true);
            if (!after.IsOk)
            {
                return Result<int>.Fail(after.Error!);
            }

            if (before.Value == after.Value)
            {
                return ToRpm(low.Value + (256 * after.Value));
            }

            if (Math.Abs(after.Value - before.Value) <= 1)
            {
                approximate = low.Value + (256 * after.Value);
            }
        }

        if (approximate.HasValue)
        {
            return ToRpm(approximate.Value);
        }

        return Result<int>.Fail(Error(ErrorCodes.Fc2004, "转速读数不一致，放弃本次采样"));
    }

    /// <summary>读原始高低字节，供诊断校准用（不做事一致性校验）。</summary>
    public Result<(byte Low, byte High)> ReadRpmBytes(int fan)
    {
        if (fan is not (0 or 1))
        {
            return Result<(byte Low, byte High)>.Fail(
                Error(ErrorCodes.Fc2005, "风扇编号必须是 0 或 1", ErrorSeverity.Rejected));
        }

        byte lowCommand = fan == 0 ? (byte)0x18 : (byte)0x16;
        byte highCommand = fan == 0 ? (byte)0x19 : (byte)0x17;

        Result<byte> low = Exchange(0xD5, lowCommand, true);
        if (!low.IsOk)
        {
            return Result<(byte Low, byte High)>.Fail(low.Error!);
        }

        Result<byte> high = Exchange(0xD5, highCommand, true);
        if (!high.IsOk)
        {
            return Result<(byte Low, byte High)>.Fail(high.Error!);
        }

        return Result<(byte Low, byte High)>.Ok((low.Value, high.Value));
    }

    /// <summary>D7/D8：按 RPM 闭环（单位 100 RPM）。用于验证转速编码与高转速控制。</summary>
    public Result<Unit> SetTargetRpm(int fan, int rpm)
    {
        if (fan is not (0 or 1))
        {
            return Result<Unit>.Fail(Error(ErrorCodes.Fc2005, "风扇编号必须是 0 或 1", ErrorSeverity.Rejected));
        }

        if (rpm is < 0 or > 16_000)
        {
            return Result<Unit>.Fail(Error(ErrorCodes.Fc2005, $"目标转速超出范围：{rpm}", ErrorSeverity.Rejected));
        }

        int units = rpm / 100;
        if (units > 255)
        {
            units = 255;
        }

        byte command = fan == 0 ? (byte)0xD7 : (byte)0xD8;
        Result<byte> result = Exchange(command, (byte)units, expectsResponse: false);
        return result.IsOk ? Result<Unit>.Ok(Unit.Value) : Result<Unit>.Fail(result.Error!);
    }

    /// <summary>直接 PWM：raw 15–193（15 关闭，193 满速）。</summary>
    public Result<Unit> SetDutyRaw(int raw)
    {
        if (raw < EcDuty.MinRaw || raw > EcDuty.MaxRaw)
        {
            return Result<Unit>.Fail(Error(
                ErrorCodes.Fc2005,
                $"PWM raw 超出范围 {EcDuty.MinRaw}–{EcDuty.MaxRaw}：{raw}",
                ErrorSeverity.Rejected));
        }

        Result<byte> result = Exchange(0xD6, (byte)raw, expectsResponse: false);
        return result.IsOk ? Result<Unit>.Ok(Unit.Value) : Result<Unit>.Fail(result.Error!);
    }

    /// <summary>D5/10：清除手动目标，交还固件自动控制。安全兜底只走这里。</summary>
    public Result<Unit> RestoreAuto()
    {
        Result<byte> result = Exchange(0xD5, 0x10, expectsResponse: false);
        return result.IsOk ? Result<Unit>.Ok(Unit.Value) : Result<Unit>.Fail(result.Error!);
    }

    private Result<byte> Exchange(byte command, byte parameter, bool expectsResponse)
    {
        Result<Unit> ready = WaitFor(StatusIbf, 0x00, "等待 EC 输入空闲");
        if (!ready.IsOk)
        {
            return Result<byte>.Fail(ready.Error!);
        }

        Result<byte> status = ReadStatus();
        if (!status.IsOk)
        {
            return Result<byte>.Fail(status.Error!);
        }

        if ((status.Value & StatusObf) != 0)
        {
            return Result<byte>.Fail(Error(ErrorCodes.Fc2001, "EC 有未取走的输出，拒绝发送新命令"));
        }

        Result<Unit> writeCommand = _io.WriteByte(CommandPort, command);
        if (!writeCommand.IsOk)
        {
            return Result<byte>.Fail(writeCommand.Error!);
        }

        Result<Unit> accept = WaitFor(StatusIbf, 0x00, "等待 EC 接收命令");
        if (!accept.IsOk)
        {
            return Result<byte>.Fail(accept.Error!);
        }

        Result<Unit> writeParameter = _io.WriteByte(DataPort, parameter);
        if (!writeParameter.IsOk)
        {
            return Result<byte>.Fail(writeParameter.Error!);
        }

        if (!expectsResponse)
        {
            Result<Unit> done = WaitFor(StatusIbf, 0x00, "等待 EC 完成命令");
            return done.IsOk ? Result<byte>.Ok(0) : Result<byte>.Fail(done.Error!);
        }

        Result<Unit> available = WaitFor(StatusObf, StatusObf, "等待 EC 输出");
        if (!available.IsOk)
        {
            return Result<byte>.Fail(available.Error!);
        }

        return _io.ReadByte(DataPort);
    }

    private Result<Unit> WaitFor(byte mask, byte expected, string message)
    {
        DateTimeOffset start = _clock.Now;
        while (true)
        {
            Result<byte> status = ReadStatus();
            if (!status.IsOk)
            {
                return Result<Unit>.Fail(status.Error!);
            }

            if ((status.Value & mask) == expected)
            {
                return Result<Unit>.Ok(Unit.Value);
            }

            if (_clock.Now - start > Timeout)
            {
                return Result<Unit>.Fail(Error(ErrorCodes.Fc2002, message + "超时"));
            }

            _clock.Sleep(PollInterval);
        }
    }

    private Result<byte> ReadStatus()
    {
        Result<byte> status = _io.ReadByte(CommandPort);
        if (!status.IsOk)
        {
            return status;
        }

        if (status.Value == 0xFF)
        {
            return Result<byte>.Fail(Error(ErrorCodes.Fc2001, "EC 状态为 0xFF，通信未就绪"));
        }

        return status;
    }

    private static Result<int> ToRpm(int count)
    {
        int? rpm = EcRpm.FromCount(count);
        return rpm is null
            ? Result<int>.Fail(Error(ErrorCodes.Fc2004, $"转速计数异常：{count}"))
            : Result<int>.Ok(rpm.Value);
    }

    private static AppError Error(string code, string message, ErrorSeverity severity = ErrorSeverity.Fault) =>
        new(code, severity, message);
}
