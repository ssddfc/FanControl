using FanControl.Abstractions;

namespace FanControl.Drivers.PawnIo;

/// <summary>
/// 已加载的 PawnIO 模块。一个实例对应一个句柄 + 一个模块，用完即释放。
/// 目前只暴露最小能力：读 MSR、读/写端口。风扇与功耗的具体语义在上层。
/// </summary>
public sealed class PawnIoModule : IDisposable
{
    private readonly PawnIoClient _client;

    private PawnIoModule(PawnIoClient client) => _client = client;

    public static Result<PawnIoModule> Open(string moduleFileName)
    {
        byte[] module;
        try
        {
            module = PawnIoModuleFiles.Load(moduleFileName);
        }
        catch (Exception ex)
        {
            return Result<PawnIoModule>.Fail(new AppError(
                ErrorCodes.Fc5003,
                ErrorSeverity.Fault,
                $"读取嵌入模块失败：{moduleFileName}",
                ex.Message));
        }

        Result<PawnIoClient> client = PawnIoClient.Open();
        if (!client.IsOk)
        {
            return Result<PawnIoModule>.Fail(client.Error!);
        }

        Result<Unit> loaded = client.Value.LoadModule(module);
        if (!loaded.IsOk)
        {
            client.Value.Dispose();
            return Result<PawnIoModule>.Fail(loaded.Error!);
        }

        return Result<PawnIoModule>.Ok(new PawnIoModule(client.Value));
    }

    public Result<ulong> ReadMsr(uint index)
    {
        Result<long[]> result = _client.Execute("ioctl_read_msr", new long[] { index }, 1);
        if (!result.IsOk)
        {
            return Result<ulong>.Fail(result.Error!);
        }

        if (result.Value.Length < 1)
        {
            return Result<ulong>.Fail(new AppError(ErrorCodes.Fc5004, ErrorSeverity.Fault, "ioctl_read_msr 没有返回值"));
        }

        return Result<ulong>.Ok(unchecked((ulong)result.Value[0]));
    }

    public Result<byte> ReadPort(ushort port)    {
        Result<long[]> result = _client.Execute("ioctl_pio_inb", new long[] { port }, 1);
        if (!result.IsOk)
        {
            return Result<byte>.Fail(result.Error!);
        }

        if (result.Value.Length < 1)
        {
            return Result<byte>.Fail(new AppError(ErrorCodes.Fc5004, ErrorSeverity.Fault, "ioctl_pio_inb 没有返回值"));
        }

        return Result<byte>.Ok((byte)(result.Value[0] & 0xFF));
    }

    /// <summary>调用任意导出函数，供探针/诊断使用；业务代码不要直接用。</summary>
    public Result<long[]> Execute(string function, long[] args, int outputLength) =>
        _client.Execute(function, args, outputLength);

    public Result<Unit> WritePort(ushort port, byte value)
    {
        Result<long[]> result = _client.Execute("ioctl_pio_outb", new long[] { port, value }, 0);
        return result.IsOk ? Result<Unit>.Ok(Unit.Value) : Result<Unit>.Fail(result.Error!);
    }

    /// <summary>写 MSR（仅 IntelMSR 白名单内的地址会成功）。</summary>
    public Result<Unit> WriteMsr(uint index, ulong value)
    {
        Result<long[]> result = _client.Execute("ioctl_write_msr", new long[] { index, unchecked((long)value) }, 0);
        return result.IsOk ? Result<Unit>.Ok(Unit.Value) : Result<Unit>.Fail(result.Error!);
    }

    public void Dispose() => _client.Dispose();
}
