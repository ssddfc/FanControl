using System.Diagnostics;
using System.Security.Principal;
using System.Text;
using FanControl.Abstractions;
using FanControl.Drivers;
using FanControl.Drivers.Ec;
using FanControl.Drivers.PawnIo;

string? outPath = null;
for (int i = 0; i < args.Length - 1; i++)
{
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

int exitCode = Run();

if (outPath is not null)
{
    string? directory = Path.GetDirectoryName(outPath);
    if (!string.IsNullOrEmpty(directory))
    {
        Directory.CreateDirectory(directory);
    }

    File.WriteAllLines(outPath, lines, new UTF8Encoding(true));
}

return exitCode;

int Run()
{
    Version? version = PawnIoStatus.InstalledVersion;

    Write("PawnIO 自检");
    Write($"  时间     {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
    Write($"  进程提权 {(IsElevated() ? "是" : "否")}");
    Write($"  PawnIO   {(version is null ? "未安装" : version.ToString())}");

    if (version is null)
    {
        Write(string.Empty);
        Write("结果：PawnIO 未安装，跳过硬件探测（退出码 2）");
        return 2;
    }

    int failures = 0;

    Result<PawnIoModule> msr = PawnIoModule.Open(PawnIoModuleFiles.IntelMsr);
    if (!msr.IsOk)
    {
        Write($"[失败] 加载 IntelMSR 模块：{msr.Error}");
        return 3;
    }

    using (PawnIoModule module = msr.Value)
    {
        Result<ulong> therm = module.ReadMsr(0x1B1);
        Result<ulong> target = module.ReadMsr(0x1A2);

        if (therm.IsOk && target.IsOk)
        {
            double? celsius = FanControl.Domain.CpuTemperature.FromMsr(therm.Value, target.Value);
            Write($"  MSR 0x1B1  {therm.Value:X16}");
            Write($"  MSR 0x1A2  {target.Value:X16}");
            Write($"  CPU 温度   {(celsius is null ? "读数异常（超出合理范围）" : $"{celsius:0.0} °C")}");
            if (celsius is null)
            {
                failures++;
            }
        }
        else
        {
            Write($"[失败] {(therm.IsOk ? target.Error : therm.Error)}");
            failures++;
        }
    }

    Result<PawnIoModule> io = PawnIoModule.Open(PawnIoModuleFiles.LpcIo);
    if (!io.IsOk)
    {
        Write($"[失败] 加载 LpcIO 模块：{io.Error}");
        return 3;
    }

    using (PawnIoModule module = io.Value)
    {
        // LpcIO 的端口白名单只允许 Super I/O 端口与它扫到的 BAR；先选 slot 让其进入就绪。
        Result<long[]> slot = module.Execute("ioctl_select_slot", new long[] { 0 }, 0);
        Write($"  select_slot(0)  {(slot.IsOk ? "OK" : slot.Error!.ToString())}");

        Result<byte> status = module.ReadPort(0x6C);
        Result<byte> data = module.ReadPort(0x68);

        if (status.IsOk && data.IsOk)
        {
            Write($"  EC 状态口 0x6C  {status.Value:X2}");
            Write($"  EC 数据口 0x68  {data.Value:X2}");
        }
        else
        {
            Write($"[已知限制] PawnIO 无法访问 0x68/0x6C：{(status.IsOk ? data.Error : status.Error)}（EC 走 inpoutx64）");
        }
    }

    Write(string.Empty);
    Write("  [对照] inpoutx64");

    try
    {
        using Process sc = Process.Start(new ProcessStartInfo("sc.exe", "start inpoutx64")
        {
            CreateNoWindow = true,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        })!;
        sc.WaitForExit(5000);
    }
    catch
    {
        // 已启动或无权启动都不影响下面的探测结果
    }

    Result<InpOutClient> inpOut = InpOutClient.Open();
    if (!inpOut.IsOk)
    {
        Write($"    打不开：{inpOut.Error}");
    }
    else
    {
        using InpOutClient client = inpOut.Value;
        Result<byte> status = client.ReadByte(0x6C);
        Result<byte> data = client.ReadByte(0x68);
        Write($"    0x6C => {(status.IsOk ? status.Value.ToString("X2") : status.Error!.ToString())}");
        Write($"    0x68 => {(data.IsOk ? data.Value.ToString("X2") : data.Error!.ToString())}");
    }

    Write(string.Empty);
    Write("  [EC 只读]");

    Result<InpOutClient> ecPort = InpOutClient.Open();
    if (!ecPort.IsOk)
    {
        Write($"    打不开：{ecPort.Error}");
    }
    else
    {
        using InpOutClient client = ecPort.Value;
        EcController ec = new(new InpOutPortIo(client), new SystemClock());
        Result<Unit> init = ec.Initialize();
        Write($"    init          {(init.IsOk ? "OK" : init.Error!.ToString())}");

        if (init.IsOk)
        {
            Result<byte> mode = ec.ReadMode();
            Write($"    E7/11 模式    {(mode.IsOk ? $"0x{mode.Value:X2}" : mode.Error!.ToString())}");

            Result<int> rpm0 = ec.ReadRpm(0);
            Result<int> rpm1 = ec.ReadRpm(1);
            Write($"    风扇0 RPM     {(rpm0.IsOk ? rpm0.Value.ToString() : rpm0.Error!.ToString())}");
            Write($"    风扇1 RPM     {(rpm1.IsOk ? rpm1.Value.ToString() : rpm1.Error!.ToString())}");
        }
    }

    Write(string.Empty);
    Write(failures == 0 ? "结果：OK（退出码 0）" : $"结果：{failures} 项失败（退出码 4）");
    return failures == 0 ? 0 : 4;
}

static bool IsElevated()
{
    using WindowsIdentity identity = WindowsIdentity.GetCurrent();
    return new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
}
