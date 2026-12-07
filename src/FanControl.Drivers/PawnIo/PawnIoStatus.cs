using Microsoft.Win32;

namespace FanControl.Drivers.PawnIo;

/// <summary>通过卸载注册表项判断 PawnIO 是否安装及其版本（与 LibreHardwareMonitor 的检测方式一致）。</summary>
public static class PawnIoStatus
{
    private const string UninstallKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\PawnIO";

    public static Version? InstalledVersion =>
        ReadVersion(RegistryView.Registry64) ?? ReadVersion(RegistryView.Registry32);

    private static Version? ReadVersion(RegistryView view)
    {
        using RegistryKey baseKey = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, view);
        using RegistryKey? key = baseKey.OpenSubKey(UninstallKey);
        string? text = key?.GetValue("DisplayVersion") as string;
        return Version.TryParse(text, out Version? version) ? version : null;
    }
}
