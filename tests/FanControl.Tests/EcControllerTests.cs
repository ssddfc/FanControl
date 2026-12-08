using FanControl.Drivers;
using FanControl.Drivers.Ec;

namespace FanControl.Tests;

public static class EcControllerTests
{
    private static EcController Create(FakePortIo port) => new(port, new FakeClock());

    [Test]
    public static void Ec_Initialize_IdleSucceeds()
    {
        FakePortIo port = new();
        Check.True(Create(port).Initialize().IsOk, "空闲 EC 应初始化成功");
    }

    [Test]
    public static void Ec_Initialize_ConsumesStaleOutput()
    {
        FakePortIo port = new() { Status = 0x01, Data = 0xAA };
        Check.True(Create(port).Initialize().IsOk, "残留输出字节应被消费");
        Check.True((port.Status & 0x01) == 0, "消费后 OBF 应清零");
    }

    [Test]
    public static void Ec_Initialize_TimesOutWhenInputBusy()
    {
        FakePortIo port = new() { AlwaysBusy = true };
        var result = Create(port).Initialize();
        Check.True(!result.IsOk, "IBF 一直忙应超时");
        Check.Equal("FC-2002", result.Error!.Code, "超时错误码");
    }

    [Test]
    public static void Ec_ReadMode_ReturnsResponse()
    {
        FakePortIo port = new();
        port.Respond(0xE7, 0x11, 0x02);
        var result = Create(port).ReadMode();
        Check.True(result.IsOk, $"读模式失败：{result.Error}");
        Check.Equal((byte)0x02, result.Value, "模式值");
    }

    [Test]
    public static void Ec_ReadRpm_ConsistentHighBytes()
    {
        FakePortIo port = new();
        port.Respond(0xD5, 0x19, 0x07, 0x07);
        port.Respond(0xD5, 0x18, 0x4C);
        var result = Create(port).ReadRpm(0);
        Check.True(result.IsOk, $"读转速失败：{result.Error}");
        Check.Equal(1868, result.Value, "count=0x074C=1868 → 1868 RPM");
    }

    [Test]
    public static void Ec_ReadRpm_ImplausibleCount_IsRejected()
    {
        // count = 0x4E20 = 20000，超过 16000 上限，应判为异常
        FakePortIo port = new();
        port.Respond(0xD5, 0x19, 0x4E, 0x4E);
        port.Respond(0xD5, 0x18, 0x20);
        var result = Create(port).ReadRpm(0);
        Check.True(!result.IsOk, "计数 20000 超过上限，应拒绝");
        Check.Equal("FC-2004", result.Error!.Code, "错误码");
    }

    [Test]
    public static void Ec_ReadRpm_Unstable_IsRejected()
    {
        FakePortIo port = new();
        port.Respond(0xD5, 0x19, 0x07, 0x00, 0x07, 0x00, 0x07, 0x00);
        port.Respond(0xD5, 0x18, 0x4C, 0x4C, 0x4C);
        var result = Create(port).ReadRpm(0);
        Check.True(!result.IsOk, "高低字节差异大于 1 应放弃采样");
        Check.Equal("FC-2004", result.Error!.Code, "错误码");
    }

    [Test]
    public static void Ec_SetDuty_RejectsOutOfRange()
    {
        FakePortIo port = new();
        var result = Create(port).SetDutyRaw(200);
        Check.True(!result.IsOk, "200 超出 15–193");
        Check.Equal("FC-2005", result.Error!.Code, "错误码");
        Check.Equal(0, port.Transactions.Count, "越界值不应触达端口");
    }

    [Test]
    public static void Ec_RestoreAuto_SendsD5_10()
    {
        FakePortIo port = new();
        var result = Create(port).RestoreAuto();
        Check.True(result.IsOk, $"恢复自动失败：{result.Error}");
        Check.Equal(1, port.Transactions.Count, "应只有一条事务");
        Check.Equal((byte)0xD5, port.Transactions[0].Command, "命令");
        Check.Equal((byte)0x10, port.Transactions[0].Parameter, "参数");
    }

    [Test]
    public static void Ec_SetTarget_DrainsStaleOutputBeforeWrite()
    {
        FakePortIo port = new() { Status = 0x01, Data = 0x42 };

        var result = Create(port).SetTargetRpm(0, 4000);

        Check.True(result.IsOk, $"应先消费残留输出再写入：{result.Error}");
        Check.Equal(1, port.Transactions.Count, "应写入一条 D7");
        Check.Equal((byte)0xD7, port.Transactions[0].Command, "命令");
        Check.Equal((byte)40, port.Transactions[0].Parameter, "4000 RPM = 40 单位");
    }

    [Test(RequiresHardware = true)]
    public static void Ec_RealReadOnly_ReturnsPlausibleValues()
    {
        var client = InpOutClient.Open();
        Check.True(client.IsOk, $"打不开 inpoutx64：{client.Error}");

        using InpOutClient port = client.Value;
        EcController ec = new(new InpOutPortIo(port), new SystemClock());

        var init = ec.Initialize();
        Check.True(init.IsOk, $"EC 初始化失败：{init.Error}");

        var mode = ec.ReadMode();
        Check.True(mode.IsOk, $"读模式失败：{mode.Error}");
        Check.True(mode.Value is 1 or 2 or 3, $"模式值异常：{mode.Value}");

        var rpm0 = ec.ReadRpm(0);
        var rpm1 = ec.ReadRpm(1);
        Check.True(rpm0.IsOk, $"读风扇 0 转速失败：{rpm0.Error}");
        Check.True(rpm1.IsOk, $"读风扇 1 转速失败：{rpm1.Error}");
        Check.True(rpm0.Value is >= 0 and <= 16000, $"风扇 0 转速异常：{rpm0.Value}");
        Check.True(rpm1.Value is >= 0 and <= 16000, $"风扇 1 转速异常：{rpm1.Value}");
    }
}
