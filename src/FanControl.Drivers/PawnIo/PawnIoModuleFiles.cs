using System.Reflection;

namespace FanControl.Drivers.PawnIo;

/// <summary>
/// 随程序嵌入的 PawnIO 模块（来自 PawnIO.Modules 0.2.12，LGPL-2.1，见 Modules/COPYING）。
/// 模块必须由 PawnIO 官方签名，自己编译的模块加载会被驱动拒绝。
/// </summary>
public static class PawnIoModuleFiles
{
    public const string IntelMsr = "IntelMSR.bin";
    public const string LpcIo = "LpcIO.bin";

    public static byte[] Load(string fileName)
    {
        Assembly assembly = typeof(PawnIoModuleFiles).Assembly;
        string resourceName = $"{assembly.GetName().Name}.PawnIo.Modules.{fileName}";
        using Stream? stream = assembly.GetManifestResourceStream(resourceName);
        if (stream is null)
        {
            throw new InvalidOperationException($"嵌入资源缺失：{resourceName}");
        }

        using MemoryStream buffer = new();
        stream.CopyTo(buffer);
        return buffer.ToArray();
    }
}
