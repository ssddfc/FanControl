using System.Diagnostics;

namespace FanControl.Setup;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        ApplicationConfiguration.Initialize();

        if (args.Contains("--uninstall-run"))
        {
            string uninstallTarget = args.FirstOrDefault(a => a.StartsWith("--target=", StringComparison.Ordinal))?[9..]
                ?? Installer.DefaultTarget;
            Application.Run(new SetupForm(uninstall: true, uninstallTarget));
            return 0;
        }

        if (args.Contains("--uninstall"))
        {
            Installer.RelaunchForUninstall(args);
            return 0;
        }

        string target = args.FirstOrDefault(a => a.StartsWith("--target=", StringComparison.Ordinal))?[9..]
            ?? Installer.DefaultTarget;

        if (args.Contains("--silent"))
        {
            IReadOnlyList<string> warnings = Installer.Install(
                target, !args.Contains("--no-desktop"), !args.Contains("--no-autostart"), _ => { });
            foreach (string warning in warnings)
            {
                Console.WriteLine("警告：" + warning);
            }

            return 0;
        }

        if (args.Contains("--silent-uninstall"))
        {
            Installer.Uninstall(target, _ => { });
            return 0;
        }

        Application.Run(new SetupForm(uninstall: false, target));
        return 0;
    }
}

/// <summary>安装/卸载的落地步骤；全部是同步耗时操作，由 UI 放到后台线程。</summary>
internal static class Installer
{
    public static string DefaultTarget => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "FanControl");

    public static string Version =>
        typeof(Installer).Assembly.GetName().Version is { } v ? $"{v.Major}.{v.Minor}.{v.Build}" : "0.0.0";

    /// <summary>从“应用和功能”启动时，把自身复制到 TEMP 再卸载，避免删除正在运行的 exe。</summary>
    public static void RelaunchForUninstall(string[] args)
    {
        string target = args.FirstOrDefault(a => a.StartsWith("--target=", StringComparison.Ordinal))?[9..]
            ?? DefaultTarget;
        string self = Environment.ProcessPath ?? throw new InvalidOperationException("找不到卸载程序自身。");
        string temp = Path.Combine(Path.GetTempPath(), "FanControlUninstall-" + Guid.NewGuid().ToString("N") + ".exe");
        File.Copy(self, temp, overwrite: true);
        Process.Start(new ProcessStartInfo(temp, $"--uninstall-run --target=\"{target}\"")
        {
            UseShellExecute = true,
        });
    }

    public static IReadOnlyList<string> Install(string target, bool desktop, bool autostart, Action<string> report)
    {
        List<string> warnings = new();

        report("关闭正在运行的 FanControl…");
        foreach (Process process in Process.GetProcessesByName("FanControl"))
        {
            try
            {
                process.Kill(entireProcessTree: true);
            }
            catch
            {
                // 已退出
            }
        }

        report("解压安装文件…");
        string temp = Path.Combine(Path.GetTempPath(), "FanControlSetup-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(temp);
        try
        {
            using Stream? payload = typeof(Installer).Assembly.GetManifestResourceStream("FanControl.Setup.payload.zip")
                ?? throw new InvalidOperationException("安装包缺少 payload（构建时未嵌入）。");
            string zip = Path.Combine(temp, "payload.zip");
            using (FileStream file = File.Create(zip))
            {
                payload.CopyTo(file);
            }

            System.IO.Compression.ZipFile.ExtractToDirectory(zip, temp, overwriteFiles: true);

            report("复制程序到 " + target + " …");
            if (Directory.Exists(target))
            {
                Directory.Delete(target, recursive: true);
            }

            Directory.CreateDirectory(target);
            CopyDirectory(Path.Combine(temp, "FanControl"), target);
            CopyDirectory(Path.Combine(temp, "fanctl"), Path.Combine(target, "fanctl"));

            report("设置目录权限…");
            Run("icacls.exe",
                $"\"{target}\" /inheritance:r /grant:r \"*S-1-5-32-544:(OI)(CI)F\" /grant:r \"*S-1-5-18:(OI)(CI)F\" /grant:r \"*S-1-5-32-545:(OI)(CI)RX\"");

            report("注册卸载程序…");
            string self = Environment.ProcessPath ?? throw new InvalidOperationException("找不到安装程序自身。");
            File.Copy(self, Path.Combine(target, "FanControlUninstall.exe"), overwrite: true);

            string exe = Path.Combine(target, "FanControl.exe");
            if (autostart)
            {
                report("注册开机任务…");
                CreateTasks(exe);
            }

            report("创建快捷方式…");
            string programData = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
            Directory.CreateDirectory(Path.Combine(programData, "FanControl", "logs"));
            if (desktop)
            {
                CreateShortcut(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "FanControl.lnk"), exe, target);
            }

            CreateShortcut(
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonStartMenu), "Programs", "FanControl.lnk"),
                exe, target);
            CreateShortcut(
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonStartMenu), "Programs", "卸载 FanControl.lnk"),
                Path.Combine(target, "FanControlUninstall.exe"), target);

            report("写入“应用和功能”条目…");
            WriteUninstallRegistry(target);

            warnings.AddRange(CheckDrivers());
            report(warnings.Count == 0 ? "安装完成。" : "安装完成，但缺少驱动。");
        }
        finally
        {
            try
            {
                Directory.Delete(temp, recursive: true);
            }
            catch
            {
                // 临时目录清理失败不影响安装
            }
        }

        return warnings;
    }

    /// <summary>
    /// 装完立刻检查两个内核驱动。缺 inpoutx64 时风扇控制根本起不来（P-16），
    /// 装完就提示，别等用户看到“Stopped”再猜。
    /// </summary>
    private static List<string> CheckDrivers()
    {
        List<string> warnings = new();
        if (!ServiceInstalled("PawnIO"))
        {
            warnings.Add("未检测到 PawnIO 驱动：CPU 温度与 PL 功耗墙不可用。安装方法见 README「环境要求」。");
        }

        if (!ServiceInstalled("inpoutx64"))
        {
            warnings.Add("未检测到 inpoutx64 驱动：风扇控制无法启动（见 docs/PITFALLS.md P-16）。");
        }

        return warnings;
    }

    private static bool ServiceInstalled(string serviceName)
    {
        using Microsoft.Win32.RegistryKey? key = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(
            @"SYSTEM\CurrentControlSet\Services\" + serviceName);
        return key is not null;
    }

    public static void Uninstall(string target, Action<string> report)
    {
        string fanctl = Path.Combine(target, "fanctl", "fanctl.exe");
        if (File.Exists(fanctl))
        {
            report("恢复固件自动（约 30 秒）…");
            Run(fanctl, "auto", wait: true);
        }

        report("停止 FanControl…");
        foreach (Process process in Process.GetProcessesByName("FanControl"))
        {
            try
            {
                process.Kill(entireProcessTree: true);
            }
            catch
            {
                // 已退出
            }
        }

        report("删除计划任务与服务…");
        Run("schtasks.exe", "/Delete /F /TN FanControl", wait: true);
        Run("schtasks.exe", "/Delete /F /TN FanControlBoot", wait: true);
        Run("sc.exe", "stop FanControlEngine", wait: true);
        Run("sc.exe", "delete FanControlEngine", wait: true);

        report("删除快捷方式与注册表条目…");
        DeleteFile(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "FanControl.lnk"));
        DeleteFile(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonStartMenu), "Programs", "FanControl.lnk"));
        DeleteFile(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonStartMenu), "Programs", "卸载 FanControl.lnk"));
        Microsoft.Win32.Registry.LocalMachine.DeleteSubKeyTree(
            @"Software\Microsoft\Windows\CurrentVersion\Uninstall\FanControl", throwOnMissingSubKey: false);

        report("删除运行数据…");
        DeleteDirectory(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "FanControl"));

        report("删除安装目录…");
        DeleteDirectory(target);

        // 从安装目录里直接跑卸载器（`FanControlUninstall.exe --silent-uninstall`）时，
        // 正在运行的 exe 删不掉自己，目录会残留一个卸载器；交给 cmd 在退出后删。
        if (Directory.Exists(target))
        {
            ScheduleDirectoryDelete(target);
        }

        report("卸载完成。用户配置与日志保留在 %APPDATA%\\FanControl。");
    }

    private static void CreateTasks(string exe)
    {
        string config = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "FanControl", "config.json");
        string programData = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
        string logDir = Path.Combine(programData, "FanControl", "logs");
        string lockPath = Path.Combine(programData, "FanControl", "engine.lock");
        string stopPath = Path.Combine(programData, "FanControl", "engine.stop");
        string sid = System.Security.Principal.WindowsIdentity.GetCurrent().User!.Value;

        string logon = $"""
<?xml version="1.0" encoding="UTF-16"?>
<Task version="1.2" xmlns="http://schemas.microsoft.com/windows/2004/02/mit/task">
  <Triggers><LogonTrigger><Enabled>true</Enabled><UserId>{sid}</UserId></LogonTrigger></Triggers>
  <Principals><Principal id="Author"><UserId>{sid}</UserId><LogonType>InteractiveToken</LogonType><RunLevel>HighestAvailable</RunLevel></Principal></Principals>
  <Settings><MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>
    <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries><StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>
    <StartWhenAvailable>true</StartWhenAvailable><Enabled>true</Enabled><ExecutionTimeLimit>PT0S</ExecutionTimeLimit><Priority>0</Priority></Settings>
  <Actions Context="Author"><Exec><Command>{exe}</Command><Arguments>--tray</Arguments></Exec></Actions>
</Task>
""";

        string bootArgs = $"--boot-engine --config \"{config}\" --log-dir \"{logDir}\" --engine-lock \"{lockPath}\" --engine-stop \"{stopPath}\"";
        string boot = $"""
<?xml version="1.0" encoding="UTF-16"?>
<Task version="1.2" xmlns="http://schemas.microsoft.com/windows/2004/02/mit/task">
  <Triggers><BootTrigger><Enabled>true</Enabled><Delay>PT0S</Delay></BootTrigger></Triggers>
  <Principals><Principal id="Author"><UserId>S-1-5-18</UserId><RunLevel>HighestAvailable</RunLevel></Principal></Principals>
  <Settings><MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>
    <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries><StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>
    <StartWhenAvailable>true</StartWhenAvailable><Enabled>true</Enabled><ExecutionTimeLimit>PT0S</ExecutionTimeLimit><Priority>0</Priority></Settings>
  <Actions Context="Author"><Exec><Command>{exe}</Command><Arguments>{bootArgs}</Arguments></Exec></Actions>
</Task>
""";

        string logonPath = Path.Combine(Path.GetTempPath(), "fc-logon-task.xml");
        string bootPath = Path.Combine(Path.GetTempPath(), "fc-boot-task.xml");
        File.WriteAllText(logonPath, logon, System.Text.Encoding.Unicode);
        File.WriteAllText(bootPath, boot, System.Text.Encoding.Unicode);
        Run("schtasks.exe", $"/Create /F /TN FanControl /XML \"{logonPath}\"", wait: true);
        Run("schtasks.exe", $"/Create /F /TN FanControlBoot /XML \"{bootPath}\"", wait: true);

        try
        {
            File.Delete(logonPath);
            File.Delete(bootPath);
        }
        catch
        {
            // 忽略
        }
    }

    private static void WriteUninstallRegistry(string target)
    {
        using Microsoft.Win32.RegistryKey key = Microsoft.Win32.Registry.LocalMachine.CreateSubKey(
            @"Software\Microsoft\Windows\CurrentVersion\Uninstall\FanControl");
        key.SetValue("DisplayName", "FanControl");
        key.SetValue("DisplayVersion", Version);
        key.SetValue("Publisher", "FanControl");
        key.SetValue("InstallLocation", target);
        key.SetValue("DisplayIcon", Path.Combine(target, "FanControl.exe"));
        key.SetValue("UninstallString", $"\"{Path.Combine(target, "FanControlUninstall.exe")}\" --uninstall");
        key.SetValue("NoModify", 1, Microsoft.Win32.RegistryValueKind.DWord);
        key.SetValue("NoRepair", 1, Microsoft.Win32.RegistryValueKind.DWord);
    }

    private static void CreateShortcut(string path, string exe, string workingDirectory)
    {
        Type? shellType = Type.GetTypeFromProgID("WScript.Shell");
        if (shellType is null)
        {
            return;
        }

        object? shell = Activator.CreateInstance(shellType);
        if (shell is null)
        {
            return;
        }

        object? shortcut = shellType.InvokeMember("CreateShortcut", System.Reflection.BindingFlags.InvokeMethod, null, shell, new object[] { path });
        if (shortcut is null)
        {
            return;
        }

        Type type = shortcut.GetType();
        type.InvokeMember("TargetPath", System.Reflection.BindingFlags.SetProperty, null, shortcut, new object[] { exe });
        type.InvokeMember("WorkingDirectory", System.Reflection.BindingFlags.SetProperty, null, shortcut, new object[] { workingDirectory });
        type.InvokeMember("IconLocation", System.Reflection.BindingFlags.SetProperty, null, shortcut, new object[] { exe + ",0" });
        type.InvokeMember("Save", System.Reflection.BindingFlags.InvokeMethod, null, shortcut, null);
    }

    private static void CopyDirectory(string source, string destination)
    {
        Directory.CreateDirectory(destination);
        foreach (string file in Directory.GetFiles(source, "*", SearchOption.AllDirectories))
        {
            string relative = Path.GetRelativePath(source, file);
            string target = Path.Combine(destination, relative);
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(file, target, overwrite: true);
        }
    }

    private static void DeleteFile(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch
        {
            // 忽略
        }
    }

    private static void DeleteDirectory(string path)
    {
        try
        {
            if (Directory.Exists(path))
            {
                Directory.Delete(path, recursive: true);
            }
        }
        catch
        {
            // 忽略
        }
    }

    private static void ScheduleDirectoryDelete(string path)
    {
        try
        {
            Process.Start(new ProcessStartInfo(
                "cmd.exe", $"/c ping 127.0.0.1 -n 3 >nul & rmdir /s /q \"{path}\"")
            {
                CreateNoWindow = true,
                UseShellExecute = false,
            });
        }
        catch
        {
            // 删不掉就留着，不影响卸载结果
        }
    }

    private static void Run(string exe, string arguments, bool wait = false)
    {
        try
        {
            using Process process = Process.Start(new ProcessStartInfo(exe, arguments)
            {
                CreateNoWindow = true,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            }) ?? throw new InvalidOperationException("无法启动 " + exe);

            process.OutputDataReceived += (_, _) => { };
            process.ErrorDataReceived += (_, _) => { };
            process.BeginOutputReadLine();
            process.BeginErrorReadLine();

            if (wait)
            {
                process.WaitForExit();
            }
        }
        catch
        {
            // 安装/卸载步骤失败时继续，由 UI 汇报
        }
    }
}
