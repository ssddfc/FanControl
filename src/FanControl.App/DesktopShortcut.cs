using System.Reflection;

namespace FanControl.App;

/// <summary>用 WScript.Shell 创建桌面快捷方式（目标为当前 exe）。</summary>
internal static class DesktopShortcut
{
    public static bool CreateDesktop()
    {
        string? executable = Environment.ProcessPath;
        if (string.IsNullOrEmpty(executable))
        {
            return false;
        }

        string desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
        return Create(executable, Path.Combine(desktop, "FanControl.lnk"));
    }

    public static bool Create(string executable, string linkPath)
    {
        try
        {
            Type? shellType = Type.GetTypeFromProgID("WScript.Shell");
            if (shellType is null)
            {
                return false;
            }

            object? shell = Activator.CreateInstance(shellType);
            if (shell is null)
            {
                return false;
            }

            object? shortcut = shellType.InvokeMember(
                "CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { linkPath });

            if (shortcut is null)
            {
                return false;
            }

            Type shortcutType = shortcut.GetType();
            shortcutType.InvokeMember("TargetPath", BindingFlags.SetProperty, null, shortcut, new object[] { executable });
            shortcutType.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, shortcut,
                new object[] { Path.GetDirectoryName(executable) ?? string.Empty });
            shortcutType.InvokeMember("IconLocation", BindingFlags.SetProperty, null, shortcut,
                new object[] { executable + ",0" });
            shortcutType.InvokeMember("Description", BindingFlags.SetProperty, null, shortcut,
                new object[] { "FanControl 风扇与功耗控制" });
            shortcutType.InvokeMember("Save", BindingFlags.InvokeMethod, null, shortcut, null);
            return true;
        }
        catch
        {
            return false;
        }
    }
}
