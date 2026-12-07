namespace FanControl.Drivers.PawnIo;

/// <summary>
/// PawnIO 协议常量。协议来自 PawnIOLib 与 LibreHardwareMonitor 的 PawnIo.cs：
/// 打开设备 → 用 IOCTL 加载一个已签名模块 → 用函数名 + long[] 调用模块导出函数。
/// </summary>
internal static class PawnIoInterop
{
    /// <summary>PawnIO 设备类型（41394 = 0xA1B2）。</summary>
    public const uint DeviceType = 41_394u << 16;

    /// <summary>加载模块：0x821 &lt;&lt; 2。</summary>
    public const uint IoctlLoadBinary = 0x821u << 2;

    /// <summary>执行函数：0x841 &lt;&lt; 2。</summary>
    public const uint IoctlExecute = 0x841u << 2;

    /// <summary>函数名缓冲区固定 32 字节（ASCII，含结尾 0）。</summary>
    public const int FunctionNameLength = 32;

    /// <summary>参数与返回值都以 64 位为单位。</summary>
    public const int ArgSize = sizeof(long);

    public static uint ControlCode(uint function) => DeviceType | function;
}
