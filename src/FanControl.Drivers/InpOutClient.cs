using System.Runtime.InteropServices;
using FanControl.Abstractions;

namespace FanControl.Drivers;

/// <summary>
/// inpoutx64 后端（对照/备选）。IOCTL 与 WinRing0、PawnIO 都不同：
/// 读 = 0x9C402004（输入 2 字节端口，输出 1 字节）；写 = 0x9C402008（输入 3 字节，输出缓冲至少 16 字节）。
/// 来源：FanControl.MechrevoPtl 的 MechrevoPtlEc.cs 实测。
/// </summary>
public sealed class InpOutClient : IDisposable
{
    public const string DevicePath = @"\\.\inpoutx64";

    private const uint IoctlRead = 0x9C402004;
    private const uint IoctlWrite = 0x9C402008;

    private IntPtr _handle;
    private bool _disposed;

    private InpOutClient(IntPtr handle) => _handle = handle;

    public static Result<InpOutClient> Open()
    {
        IntPtr handle = NativeIo.CreateFileW(
            DevicePath,
            NativeIo.GenericReadWrite,
            NativeIo.ShareReadWrite,
            IntPtr.Zero,
            NativeIo.OpenExisting,
            NativeIo.FileAttributeNormal,
            IntPtr.Zero);

        if (handle == IntPtr.Zero || handle == NativeIo.InvalidHandle)
        {
            int win32 = Marshal.GetLastWin32Error();
            string message = win32 == 5
                ? "打开 inpoutx64 被拒绝：需要管理员权限"
                : "打不开 inpoutx64：服务未启动（sc start inpoutx64）";
            return Result<InpOutClient>.Fail(new AppError(ErrorCodes.Fc5011, ErrorSeverity.Fault, message, $"Win32={win32}"));
        }

        return Result<InpOutClient>.Ok(new InpOutClient(handle));
    }

    public Result<byte> ReadByte(ushort port)
    {
        byte[] input = BitConverter.GetBytes(port);
        byte[] output = new byte[1];

        bool ok = NativeIo.DeviceIoControl(_handle, IoctlRead, input, 2, output, 1, out _, IntPtr.Zero);
        if (!ok)
        {
            int win32 = Marshal.GetLastWin32Error();
            return Result<byte>.Fail(new AppError(ErrorCodes.Fc5012, ErrorSeverity.Fault, $"读端口 0x{port:X} 失败", $"Win32={win32}"));
        }

        return Result<byte>.Ok(output[0]);
    }

    public Result<Unit> WriteByte(ushort port, byte value)
    {
        byte[] input = new byte[3];
        BitConverter.GetBytes(port).CopyTo(input, 0);
        input[2] = value;
        byte[] output = new byte[16];

        bool ok = NativeIo.DeviceIoControl(_handle, IoctlWrite, input, 3, output, 16, out _, IntPtr.Zero);
        if (!ok)
        {
            int win32 = Marshal.GetLastWin32Error();
            return Result<Unit>.Fail(new AppError(ErrorCodes.Fc5013, ErrorSeverity.Fault, $"写端口 0x{port:X} 失败", $"Win32={win32}"));
        }

        return Result<Unit>.Ok(Unit.Value);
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
