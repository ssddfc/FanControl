using System.Runtime.InteropServices;
using FanControl.Abstractions;
using FanControl.Drivers.Config;
using FanControl.Drivers.Logging;

namespace FanControl.App;

/// <summary>
/// 最小 Windows 服务宿主（不依赖 NuGet）：开机由 SCM 启动无界面引擎，
/// 早于 Task Scheduler 的 ONSTART 任务；GUI 仍用停止文件交接。
/// 失败时只影响本服务，ONSTART 任务（FanControlBoot）仍可兜底。
/// </summary>
internal static class ServiceHost
{
    private const uint ServiceWin32OwnProcess = 0x00000010;
    private const uint StateStopped = 0x00000001;
    private const uint StateStartPending = 0x00000002;
    private const uint StateRunning = 0x00000004;
    private const uint AcceptStop = 0x00000001;
    private const uint AcceptShutdown = 0x00000004;
    private const uint ControlStop = 0x00000001;
    private const uint ControlShutdown = 0x00000005;

    private static readonly ServiceMainDelegate ServiceMainCallback = ServiceMain;
    private static readonly HandlerExDelegate HandlerCallback = Handler;

    private static IntPtr _statusHandle;
    private static CancellationTokenSource? _cancellation;
    private static string[] _arguments = Array.Empty<string>();

    public static int Run(string[] args)
    {
        _arguments = args;

        ServiceTableEntry[] table =
        {
            new() { ServiceName = "FanControlEngine", ServiceProc = ServiceMainCallback },
            new() { ServiceName = null, ServiceProc = null },
        };

        if (!StartServiceCtrlDispatcherW(table))
        {
            FileLog.Error("service", "StartServiceCtrlDispatcher 失败：" + Marshal.GetLastWin32Error());
            return 3;
        }

        return 0;
    }

    private static void ServiceMain(int argc, IntPtr argv)
    {
        try
        {
            _statusHandle = RegisterServiceCtrlHandlerExW("FanControlEngine", HandlerCallback, IntPtr.Zero);
            if (_statusHandle == IntPtr.Zero)
            {
                return;
            }

            ReportStatus(StateStartPending, 0, 8000);

            string configPath = Value("--config") ?? JsonConfigStore.DefaultPath;
            string lockPath = Value("--engine-lock") ?? EngineHandoff.LockPath;
            string stopPath = Value("--engine-stop") ?? EngineHandoff.StopPath;

            AppConfig config = new JsonConfigStore(configPath).Load().Config;
            _cancellation = new CancellationTokenSource();

            Thread worker = new(() =>
            {
                int result = HeadlessEngine.Run(config, configPath, lockPath, stopPath, _cancellation.Token, waitForDrivers: true);

                if (result is 2 or 3)
                {
                    // 引擎没起来：服务保持运行但空闲，ONSTART 任务会兜底。
                    FileLog.Warn("service", "服务引擎未接管，保持空闲等待停止：" + result);
                }

                _cancellation.Token.WaitHandle.WaitOne();
                ReportStatus(StateStopped, 0, 0);
            })
            {
                IsBackground = false,
                Name = "FanControl.ServiceEngine",
            };

            worker.Start();
            ReportStatus(StateRunning, AcceptStop | AcceptShutdown, 0);
        }
        catch (Exception ex)
        {
            FileLog.Error("service", "ServiceMain 异常：" + ex);
            ReportStatus(StateStopped, 0, 0);
        }
    }

    private static uint Handler(uint control, uint eventType, IntPtr eventData, IntPtr context)
    {
        if (control is ControlStop or ControlShutdown)
        {
            _cancellation?.Cancel();
        }

        return 0;
    }

    private static void ReportStatus(uint state, uint accepted, uint waitHint)
    {
        if (_statusHandle == IntPtr.Zero)
        {
            return;
        }

        ServiceStatus status = new()
        {
            ServiceType = ServiceWin32OwnProcess,
            CurrentState = state,
            ControlsAccepted = accepted,
            CheckPoint = 0,
            WaitHint = waitHint,
        };

        SetServiceStatus(_statusHandle, ref status);
    }

    private static string? Value(string name)
    {
        for (int i = 0; i < _arguments.Length - 1; i++)
        {
            if (_arguments[i] == name)
            {
                return _arguments[i + 1];
            }
        }

        return null;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ServiceStatus
    {
        public uint ServiceType;
        public uint CurrentState;
        public uint ControlsAccepted;
        public uint Win32ExitCode;
        public uint ServiceSpecificExitCode;
        public uint CheckPoint;
        public uint WaitHint;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct ServiceTableEntry
    {
        [MarshalAs(UnmanagedType.LPWStr)]
        public string? ServiceName;

        public ServiceMainDelegate? ServiceProc;
    }

    private delegate void ServiceMainDelegate(int argc, IntPtr argv);

    private delegate uint HandlerExDelegate(uint control, uint eventType, IntPtr eventData, IntPtr context);

    [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern bool StartServiceCtrlDispatcherW([In] ServiceTableEntry[] table);

    [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern IntPtr RegisterServiceCtrlHandlerExW(
        string serviceName,
        HandlerExDelegate handler,
        IntPtr context);

    [DllImport("advapi32.dll", SetLastError = true)]
    private static extern bool SetServiceStatus(IntPtr handle, ref ServiceStatus status);
}
