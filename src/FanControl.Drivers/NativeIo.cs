using System.Runtime.InteropServices;

namespace FanControl.Drivers;

/// <summary>kernel32 的最小 P/Invoke 集合，供各驱动后端共用，避免重复声明。</summary>
internal static class NativeIo
{
    public static readonly IntPtr InvalidHandle = new(-1);

    public const uint GenericReadWrite = 0xC0000000;
    public const uint ShareReadWrite = 0x00000003;
    public const uint OpenExisting = 3;
    public const uint FileAttributeNormal = 0x80;

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    public static extern IntPtr CreateFileW(
        string fileName,
        uint desiredAccess,
        uint shareMode,
        IntPtr securityAttributes,
        uint creationDisposition,
        uint flagsAndAttributes,
        IntPtr templateFile);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool DeviceIoControl(
        IntPtr device,
        uint ioControlCode,
        byte[]? inBuffer,
        uint inBufferSize,
        byte[]? outBuffer,
        uint outBufferSize,
        out uint bytesReturned,
        IntPtr overlapped);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool CloseHandle(IntPtr handle);
}
