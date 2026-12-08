using Microsoft.Win32;

namespace FanControl.Drivers;

/// <summary>
/// 机型校验：EC 命令是 P916F-PTL 专用的，写之前必须确认不是别的机器。
/// 只读诊断不受限制；可用环境变量 FANCONTROL_ALLOW_UNSUPPORTED=1 强制放行（开发用）。
/// </summary>
public static class HardwareIdentity
{
    public const string OverrideVariable = "FANCONTROL_ALLOW_UNSUPPORTED";

    /// <summary>SMBIOS SystemProductName，读不到返回空串。</summary>
    public static string CurrentModel
    {
        get
        {
            try
            {
                using RegistryKey? key = Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\BIOS");
                return (key?.GetValue("SystemProductName") as string)?.Trim() ?? string.Empty;
            }
            catch
            {
                return string.Empty;
            }
        }
    }

    /// <summary>纯匹配逻辑，便于测试。接受 XINGYAO / P916F / MECHREVO 字样。</summary>
    public static bool Matches(string? model)
    {
        if (string.IsNullOrWhiteSpace(model))
        {
            return false;
        }

        string value = model.ToUpperInvariant();
        return value.Contains("XINGYAO", StringComparison.Ordinal)
            || value.Contains("P916F", StringComparison.Ordinal)
            || value.Contains("MECHREVO", StringComparison.Ordinal);
    }

    public static bool IsSupported(out string model)
    {
        model = CurrentModel;

        if (string.Equals(Environment.GetEnvironmentVariable(OverrideVariable), "1", StringComparison.Ordinal))
        {
            return true;
        }

        return Matches(model);
    }
}
