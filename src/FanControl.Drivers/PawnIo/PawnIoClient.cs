using System.Runtime.InteropServices;
using System.Text;
using FanControl.Abstractions;
using FanControl.Drivers.Logging;

namespace FanControl.Drivers.PawnIo;

/// <summary>
/// PawnIO 客户端：一个句柄只承载一个已加载模块。
/// 所有失败都返回 Result，不抛异常（驱动缺失/拒绝访问是常态，不是异常）。
/// </summary>
public sealed class PawnIoClient : IDisposable
{
    public const string DevicePath = @"\\?\GLOBALROOT\Device\PawnIO";

    private const uint GenericReadWrite = 0xC0000000;
    private const uint ShareReadWrite = 0x00000003;
    private const uint OpenExisting = 3;
    private const uint FileAttributeNormal = 0x80;

    private IntPtr _handle;
    private bool _disposed;

    private PawnIoClient(IntPtr handle) => _handle = handle;

    public bool IsOpen => !_disposed && _handle != IntPtr.Zero && _handle != NativeIo.InvalidHandle;

    public static Result<PawnIoClient> Open()
    {
        IntPtr handle = OpenDevice();
        int win32 = Marshal.GetLastWin32Error();

        // DEMAND_START 驱动在重启后可能未加载；先尝试拉起服务再重开一次。
        if (IsInvalid(handle) && win32 == 2)
        {
            FileLog.Warn("driver", "PawnIO 服务未运行，尝试 sc start");
            if (DriverService.TryStart("PawnIO", TimeSpan.FromSeconds(5)))
            {
                Thread.Sleep(200);
                handle = OpenDevice();
                win32 = Marshal.GetLastWin32Error();
            }
        }

        if (IsInvalid(handle))
        {
            string message = win32 == 5
                ? "打开 PawnIO 被拒绝：需要管理员权限"
                : "打不开 PawnIO 设备：驱动未安装或未启动";
            return Result<PawnIoClient>.Fail(new AppError(ErrorCodes.Fc5002, ErrorSeverity.Fault, message, $"Win32={win32}"));
        }

        return Result<PawnIoClient>.Ok(new PawnIoClient(handle));
    }

    private static IntPtr OpenDevice() => NativeIo.CreateFileW(
        DevicePath,
        GenericReadWrite,
        ShareReadWrite,
        IntPtr.Zero,
        OpenExisting,
        FileAttributeNormal,
        IntPtr.Zero);

    private static bool IsInvalid(IntPtr handle) =>
        handle == IntPtr.Zero || handle == NativeIo.InvalidHandle;

    public Result<Unit> LoadModule(byte[] module)
    {
        if (module.Length == 0)
        {
            return Result<Unit>.Fail(new AppError(ErrorCodes.Fc5003, ErrorSeverity.Rejected, "PawnIO 模块内容为空"));
        }

        bool ok = NativeIo.DeviceIoControl(
            _handle,
            PawnIoInterop.ControlCode(PawnIoInterop.IoctlLoadBinary),
            module,
            (uint)module.Length,
            null,
            0,
            out _,
            IntPtr.Zero);

        if (!ok)
        {
            int win32 = Marshal.GetLastWin32Error();
            return Result<Unit>.Fail(new AppError(
                ErrorCodes.Fc5003,
                ErrorSeverity.Fault,
                "加载 PawnIO 模块失败：签名无效或版本不匹配",
                $"Win32={win32}"));
        }

        return Result<Unit>.Ok(Unit.Value);
    }

    /// <summary>调用模块导出函数。input 以 long[] 传入，按 64 位对齐；outputLength 是期望的 64 位返回个数。</summary>
    public Result<long[]> Execute(string function, long[] args, int outputLength)
    {
        if (string.IsNullOrWhiteSpace(function))
        {
            return Result<long[]>.Fail(new AppError(ErrorCodes.Fc5004, ErrorSeverity.Rejected, "PawnIO 函数名为空"));
        }

        byte[] input = new byte[PawnIoInterop.FunctionNameLength + args.Length * PawnIoInterop.ArgSize];
        byte[] name = Encoding.ASCII.GetBytes(function);
        Buffer.BlockCopy(name, 0, input, 0, Math.Min(PawnIoInterop.FunctionNameLength - 1, name.Length));
        for (int i = 0; i < args.Length; i++)
        {
            Buffer.BlockCopy(
                BitConverter.GetBytes(args[i]),
                0,
                input,
                PawnIoInterop.FunctionNameLength + i * PawnIoInterop.ArgSize,
                PawnIoInterop.ArgSize);
        }

        byte[] output = new byte[Math.Max(1, outputLength) * PawnIoInterop.ArgSize];

        bool ok = NativeIo.DeviceIoControl(
            _handle,
            PawnIoInterop.ControlCode(PawnIoInterop.IoctlExecute),
            input,
            (uint)input.Length,
            output,
            (uint)output.Length,
            out uint bytesReturned,
            IntPtr.Zero);

        if (!ok)
        {
            int win32 = Marshal.GetLastWin32Error();
            return Result<long[]>.Fail(new AppError(
                ErrorCodes.Fc5004,
                ErrorSeverity.Fault,
                $"执行 PawnIO 函数失败：{function}",
                $"Win32={win32}"));
        }

        long[] values = new long[bytesReturned / PawnIoInterop.ArgSize];
        Buffer.BlockCopy(output, 0, values, 0, (int)bytesReturned);
        return Result<long[]>.Ok(values);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        if (_handle != IntPtr.Zero && _handle != NativeIo.InvalidHandle)
        {
            NativeIo.CloseHandle(_handle);
        }

        _handle = IntPtr.Zero;
    }
}
