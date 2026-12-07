using System.Security.Principal;
using System.Text;
using FanControl.Abstractions;
using FanControl.Drivers.PawnIo;

Console.OutputEncoding = Encoding.UTF8;

Version? version = PawnIoStatus.InstalledVersion;

Console.WriteLine("PawnIO 自检");
Console.WriteLine($"  时间     {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
Console.WriteLine($"  进程提权 {(IsElevated() ? "是" : "否")}");
Console.WriteLine($"  PawnIO   {(version is null ? "未安装" : version.ToString())}");

if (version is null)
{
    Console.WriteLine();
    Console.WriteLine("结果：PawnIO 未安装，跳过硬件探测（退出码 2）");
    return 2;
}

int failures = 0;

Result<PawnIoModule> msr = PawnIoModule.Open(PawnIoModuleFiles.IntelMsr);
if (!msr.IsOk)
{
    Console.WriteLine($"[失败] 加载 IntelMSR 模块：{msr.Error}");
    return 3;
}

using (PawnIoModule module = msr.Value)
{
    Result<ulong> therm = module.ReadMsr(0x1B1);
    Result<ulong> target = module.ReadMsr(0x1A2);

    if (therm.IsOk && target.IsOk)
    {
        double? celsius = FanControl.Domain.CpuTemperature.FromMsr(therm.Value, target.Value);
        Console.WriteLine($"  MSR 0x1B1  {therm.Value:X16}");
        Console.WriteLine($"  MSR 0x1A2  {target.Value:X16}");
        Console.WriteLine($"  CPU 温度   {(celsius is null ? "读数异常（超出合理范围）" : $"{celsius:0.0} °C")}");
        if (celsius is null)
        {
            failures++;
        }
    }
    else
    {
        Print(therm.IsOk ? target.Error : therm.Error);
        failures++;
    }
}

Result<PawnIoModule> io = PawnIoModule.Open(PawnIoModuleFiles.LpcIo);
if (!io.IsOk)
{
    Console.WriteLine($"[失败] 加载 LpcIO 模块：{io.Error}");
    return 3;
}

using (PawnIoModule module = io.Value)
{
    Result<byte> status = module.ReadPort(0x6C);
    Result<byte> data = module.ReadPort(0x68);

    if (status.IsOk && data.IsOk)
    {
        Console.WriteLine($"  EC 状态口 0x6C  {status.Value:X2}");
        Console.WriteLine($"  EC 数据口 0x68  {data.Value:X2}");
    }
    else
    {
        Print(status.IsOk ? data.Error : status.Error);
        failures++;
    }
}

Console.WriteLine();
Console.WriteLine(failures == 0 ? "结果：OK（退出码 0）" : $"结果：{failures} 项失败（退出码 4）");
return failures == 0 ? 0 : 4;

static void Print(AppError? error)
{
    Console.WriteLine($"[失败] {error}");
}

static bool IsElevated()
{
    using WindowsIdentity identity = WindowsIdentity.GetCurrent();
    return new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
}
