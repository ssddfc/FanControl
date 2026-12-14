using System.Diagnostics;
using System.Text;
using FanControl.Abstractions;
using FanControl.App;
using FanControl.Drivers.Config;
using FanControl.Drivers.Logging;

internal static class Program
{
    private static readonly Stopwatch StartupWatch = new();
    private static RuntimeController? runtimeHolder;
    private static EventWaitHandle? showSignal;

    [STAThread]
    private static int Main(string[] args)
    {
        StartupWatch.Restart();
        FileLog.Configure(ArgValue(args, "--log-dir") ?? FileLog.DirectoryName);
        long bootMs = Environment.TickCount64;
        DateTime bootTime = DateTime.Now.AddMilliseconds(-bootMs);
        Log(
            $"Main 进入 args=[{string.Join(' ', args)}] pid={Environment.ProcessId} " +
            $"bootMs={bootMs} boot≈{bootTime:HH:mm:ss} startupMs={StartupWatch.ElapsedMilliseconds}");

        // Windows 服务模式：由 SCM 在开机早期启动，必须在互斥体/WinForms 之前分流。
        if (args.Contains("--service"))
        {
            return ServiceHost.Run(args);
        }

        Mutex? mutex = null;
        bool created = true;

        // 开机引擎在 session 0 运行，不参与托盘单实例互斥。
        if (args.Contains("--boot-engine"))
        {
            return Run(args);
        }

        try
        {
            mutex = new Mutex(true, @"Local\FanControl.Tray", out created);
        }
        catch (Exception ex)
        {
            Log("互斥体创建失败：" + ex.Message);
        }

        showSignal = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\FanControl.Show", out _);

        if (!created)
        {
            Log("已有实例在运行，唤起主窗口");
            showSignal.Set();
            mutex?.Dispose();
            showSignal.Dispose();
            return 0;
        }

        try
        {
            return Run(args);
        }
        finally
        {
            mutex?.Dispose();
        }
    }

    private static string? ArgValue(string[] args, string name)
    {
        for (int i = 0; i < args.Length - 1; i++)
        {
            if (args[i] == name)
            {
                return args[i + 1];
            }
        }

        return null;
    }

    private static int Run(string[] args)
    {
        if (args.Contains("--install-autostart"))
        {
            bool ok = AutoStart.Enable(Environment.ProcessPath ?? string.Empty);
            Console.WriteLine(ok ? "已创建开机自启任务（ONLOGON / 最高权限）" : "创建开机自启任务失败");
            return ok ? 0 : 3;
        }

        if (args.Contains("--remove-autostart"))
        {
            bool ok = AutoStart.Disable();
            Console.WriteLine(ok ? "已移除开机自启任务" : "移除失败或任务不存在");
            return ok ? 0 : 3;
        }

        if (args.Contains("--create-shortcut"))
        {
            bool ok = DesktopShortcut.CreateDesktop();
            Console.WriteLine(ok ? "已在桌面创建快捷方式" : "创建快捷方式失败");
            return ok ? 0 : 3;
        }

        string configPath = ArgValue(args, "--config") ?? JsonConfigStore.DefaultPath;
        JsonConfigStore store = new(configPath);
        ConfigLoadResult loaded = store.Load();

        string lockPath = ArgValue(args, "--engine-lock") ?? EngineHandoff.LockPath;
        string stopPath = ArgValue(args, "--engine-stop") ?? EngineHandoff.StopPath;

        if (args.Contains("--boot-engine"))
        {
            return BootEngine.Run(loaded.Config, configPath, lockPath, stopPath);
        }

        if (args.Contains("--selftest"))
        {
            return SelfTest(loaded.Config, args);
        }

        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
            FileLog.Error("crash", e.ExceptionObject?.ToString() ?? "unknown");

        Log($"配置加载完成 startupMs={StartupWatch.ElapsedMilliseconds}");

        RuntimeController runtime = new(loaded.Config, configPath);
        runtimeHolder = runtime;

        Microsoft.Win32.SystemEvents.PowerModeChanged += (_, e) =>
        {
            if (e.Mode == Microsoft.Win32.PowerModes.Resume)
            {
                FileLog.Info("power", "系统唤醒");
                runtimeHolder?.Reapply();
            }
        };

        // 先把风扇接管起来，再做 WinForms 初始化：UI 冷启动可能耗时数秒，
        // 不应占在“开机到控速”的关键路径上。
        // 若开机引擎还在跑，先让它恢复自动并退出，避免两个进程同时写 EC。
        bool released = EngineHandoff.WaitForRelease(lockPath, stopPath, TimeSpan.FromSeconds(6), out string handoff);
        Log("交接：" + handoff + (released ? string.Empty : "（继续启动，可能短暂争用 EC）"));

        // P-16：全新系统/刚装完驱动时，驱动可能还没就绪（实测相差 4 s），
        // 直接启动会失败并停在 Stopped；这里先等一会，驱动没装则立即返回。
        DriverProbe.WaitUntilReady(TimeSpan.FromSeconds(10), message => Log("驱动：" + message));

        bool started = runtime.StartProfile(loaded.Config.ActiveProfile);
        Log(
            $"引擎启动 {(started ? "OK" : runtime.Status)} bootMs={Environment.TickCount64} " +
            $"startupMs={StartupWatch.ElapsedMilliseconds}");
        runtime.EnsureBatteryCharge();

        ApplicationConfiguration.Initialize();
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += (_, e) =>
        {
            FileLog.Error("crash", e.Exception.ToString());
            MessageBox.Show(
                "FanControl 发生未处理异常，已写入日志：" + Environment.NewLine + e.Exception.Message,
                "FanControl", MessageBoxButtons.OK, MessageBoxIcon.Error);
        };
        Log($"WinForms 初始化完成 startupMs={StartupWatch.ElapsedMilliseconds}");

        FanProfileConfig? startupProfile = loaded.Config.FindProfile(loaded.Config.ActiveProfile);
        PowerLimitSettingsConfig startupPower = loaded.Config.PowerLimitFor(startupProfile);
        if (startupPower.Locked)
        {
            Result<Unit> locked = runtime.EnablePowerLimitLock(startupPower.ToPowerLimit());
            Log("PL 锁定：" + (locked.IsOk ? "已启用" : locked.Error!.ToString()));
        }

        try
        {
            using TrayApp tray = new(runtime, loaded, started, args.Contains("--show-ui"));
            Thread watcher = new(() =>
            {
                while (true)
                {
                    showSignal?.WaitOne();
                    try
                    {
                        tray.ShowFromOtherInstance();
                    }
                    catch (Exception ex)
                    {
                        FileLog.Warn("instance", "唤起主窗口失败：" + ex.Message);
                    }
                }
            })
            {
                IsBackground = true,
                Name = "FanControl.SingleInstance",
            };
            watcher.Start();

            Log(
                $"托盘已创建，进入消息循环 bootMs={Environment.TickCount64} " +
                $"startupMs={StartupWatch.ElapsedMilliseconds}");
            Application.Run();
            Log("消息循环退出");
        }
        catch (Exception ex)
        {
            Log("托盘异常：" + ex);
            return 3;
        }
        finally
        {
            runtime.Dispose();
        }

        return 0;
    }

    private static void Log(string message)
    {
        try
        {
            string directory = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "FanControl");
            Directory.CreateDirectory(directory);
            File.AppendAllText(
                Path.Combine(directory, "startup.log"),
                $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} {message}{Environment.NewLine}");
        }
        catch
        {
            // 日志失败不影响启动
        }
    }

    private static int SelfTest(AppConfig config, string[] args)
    {
        int seconds = 8;
        string? outPath = null;

        for (int i = 0; i < args.Length - 1; i++)
        {
            if (args[i] == "--seconds" && int.TryParse(args[i + 1], out int parsed))
            {
                seconds = parsed;
            }

            if (args[i] == "--out")
            {
                outPath = args[i + 1];
            }
        }

        List<string> lines = new();
        void Write(string text)
        {
            Console.WriteLine(text);
            lines.Add(text);
        }

        RuntimeController runtime = new(config);
        bool started = runtime.StartProfile(config.ActiveProfile);
        Write($"启动 {config.ActiveProfile}：{(started ? "OK" : runtime.Status)}");

        try
        {
            for (int i = 1; i <= seconds; i++)
            {
                Thread.Sleep(1000);
                SystemSnapshot snapshot = runtime.Snapshot;
                Write($"t+{i}s  {snapshot.State}  温度 {snapshot.CpuCelsius:0.0} °C  目标 {snapshot.TargetFan0Rpm}  实测 {snapshot.Fan0Rpm} RPM");
            }
        }
        finally
        {
            runtime.StopEngine();
        }

        Write("已恢复自动");

        if (outPath is not null)
        {
            File.WriteAllLines(outPath, lines, new UTF8Encoding(true));
        }

        return started ? 0 : 3;
    }
}
