using FanControl.Abstractions;
using FanControl.Domain;
using FanControl.Drivers.PawnIo;

namespace FanControl.Tests;

public static class PawnIoModuleTests
{
    [Test]
    public static void PawnIoModules_AreEmbedded()
    {
        byte[] msr = PawnIoModuleFiles.Load(PawnIoModuleFiles.IntelMsr);
        byte[] io = PawnIoModuleFiles.Load(PawnIoModuleFiles.LpcIo);
        Check.True(msr.Length > 1000, $"IntelMSR.bin 已嵌入（{msr.Length} 字节）");
        Check.True(io.Length > 1000, $"LpcIO.bin 已嵌入（{io.Length} 字节）");
    }

    [Test]
    public static void PawnIoStatus_ReadsWithoutThrowing()
    {
        Version? version = PawnIoStatus.InstalledVersion;
        Check.True(version is null || version.Major > 0, "版本号要么为空要么有效");
    }

    [Test]
    public static void PawnIoClient_Open_ReturnsResultInsteadOfThrowing()
    {
        Result<PawnIoClient> result = PawnIoClient.Open();
        if (PawnIoStatus.InstalledVersion is null)
        {
            Check.True(!result.IsOk && result.Error!.Code == "FC-5002", "未安装时返回 FC-5002");
        }
        else if (result.IsOk)
        {
            result.Value.Dispose();
        }
    }

    [Test(RequiresHardware = true)]
    public static void PawnIo_ReadsCpuTemperature()
    {
        Result<PawnIoModule> module = PawnIoModule.Open(PawnIoModuleFiles.IntelMsr);
        Check.True(module.IsOk, $"加载 IntelMSR 失败：{module.Error}");

        using PawnIoModule session = module.Value;
        Result<ulong> therm = session.ReadMsr(0x1B1);
        Result<ulong> target = session.ReadMsr(0x1A2);
        Check.True(therm.IsOk, $"读 MSR 0x1B1 失败：{therm.Error}");
        Check.True(target.IsOk, $"读 MSR 0x1A2 失败：{target.Error}");

        double? celsius = CpuTemperature.FromMsr(therm.Value, target.Value);
        Check.True(celsius is not null, $"温度读数异常：0x1B1={therm.Value:X16} 0x1A2={target.Value:X16}");
        Check.True(celsius!.Value > 20 && celsius.Value < 100, $"温度不合理：{celsius:0.0} °C");
    }

    [Test(RequiresHardware = true)]
    public static void PawnIo_ReadsEcStatusPort()
    {
        Result<PawnIoModule> module = PawnIoModule.Open(PawnIoModuleFiles.LpcIo);
        Check.True(module.IsOk, $"加载 LpcIO 失败：{module.Error}");

        using PawnIoModule session = module.Value;
        Result<byte> status = session.ReadPort(0x6C);
        Check.True(status.IsOk, $"读 0x6C 失败：{status.Error}");
        Check.True(status.Value != 0xFF, "EC 状态口返回 0xFF，通信未就绪");
    }
}
