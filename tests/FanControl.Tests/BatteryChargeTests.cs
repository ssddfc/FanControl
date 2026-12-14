using FanControl.Abstractions;
using FanControl.Drivers.Ec;
using FanControl.Domain;

namespace FanControl.Tests;

/// <summary>电池充电上限：范围规则与 EC PM2 厂商命令（F1/F2/F3，docs/HARDWARE.md §9）。</summary>
public static class BatteryChargeTests
{
    private static EcController Create(FakePortIo port) => new(port, new FakeClock());

    [Test]
    public static void BatteryChargeRules_Allows80To100Only()
    {
        Check.True(BatteryChargeRules.TryValidate(80, out _), "80 应通过");
        Check.True(BatteryChargeRules.TryValidate(100, out _), "100 应通过");
        Check.True(!BatteryChargeRules.TryValidate(79, out string? low), "79 应被拒绝");
        Check.True(low is not null, "79 应带错误信息");
        Check.True(!BatteryChargeRules.TryValidate(101, out _), "101 应被拒绝");
        Check.True(!BatteryChargeRules.IsLimitActive(100), "100% 视为关闭");
        Check.True(BatteryChargeRules.IsLimitActive(80), "80% 为启用");
    }

    [Test]
    public static void EcBattery_Read_ReturnsThresholds()
    {
        FakePortIo port = new();
        port.Respond(0xF1, 0x12, 1);
        port.Respond(0xF1, 0x13, 80);
        port.Respond(0xF1, 0x14, 100);

        Result<BatteryChargeState> result = Create(port).ReadBatteryLimit();
        Check.True(result.IsOk, $"读取失败：{result.Error}");
        Check.True(result.Value.Enabled, "enabled");
        Check.Equal(80, result.Value.LowerPercent, "lower");
        Check.Equal(100, result.Value.UpperPercent, "upper");
    }

    [Test]
    public static void EcBattery_Read_RejectsImplausibleValues()
    {
        FakePortIo port = new();
        port.Respond(0xF1, 0x12, 2);
        port.Respond(0xF1, 0x13, 80);
        port.Respond(0xF1, 0x14, 100);

        Result<BatteryChargeState> result = Create(port).ReadBatteryLimit();
        Check.True(!result.IsOk, "enabled=2 应判为异常");
        Check.Equal("FC-6001", result.Error!.Code, "异常错误码");
    }

    [Test]
    public static void EcBattery_SetLimit_WritesProtocolOrderAndVerifies()
    {
        FakePortIo port = new();
        port.Respond(0xF1, 0x12, 0, 1);
        port.Respond(0xF1, 0x13, 0, 80);
        port.Respond(0xF1, 0x14, 0, 100);
        port.Respond(0xF3, 100, 100);
        port.Respond(0xF2, 80, 80);

        Result<Unit> result = Create(port).SetBatteryLimit(80);
        Check.True(result.IsOk, $"设置失败：{result.Error}");

        List<string> writes = port.Transactions.Select(t => $"{t.Command:X2}/{t.Parameter:X2}").ToList();
        int index = writes.IndexOf("F1/10");
        Check.True(index >= 0, "应发送 F1 10 关闭");
        Check.Equal("F3/64", writes[index + 1], "接着设上阈值 100");
        Check.Equal("F2/50", writes[index + 2], "接着设下阈值 80");
        Check.Equal("F1/11", writes[index + 3], "最后启用");
    }

    [Test]
    public static void EcBattery_SetLimit_RejectsOutOfRange()
    {
        FakePortIo port = new();
        Result<Unit> result = Create(port).SetBatteryLimit(79);
        Check.True(!result.IsOk, "79 应被拒绝");
        Check.Equal("FC-6004", result.Error!.Code, "范围错误码");
        Check.True(port.Transactions.Count == 0, "非法参数不应访问 EC");
    }

    [Test]
    public static void EcBattery_SetLimit_EchoMismatchFails()
    {
        FakePortIo port = new();
        port.Respond(0xF1, 0x12, 0);
        port.Respond(0xF1, 0x13, 0);
        port.Respond(0xF1, 0x14, 0);
        port.Respond(0xF3, 100, 99);
        port.Respond(0xF3, 0, 0);
        port.Respond(0xF2, 0, 0);

        Result<Unit> result = Create(port).SetBatteryLimit(80);
        Check.True(!result.IsOk, "回显不一致应失败");
        Check.Equal("FC-6002", result.Error!.Code, "回显错误码");
    }

    [Test]
    public static void EcBattery_SetLimit_ReadBackMismatchFails()
    {
        FakePortIo port = new();
        port.Respond(0xF1, 0x12, 0, 1);
        port.Respond(0xF1, 0x13, 0, 80);
        port.Respond(0xF1, 0x14, 0, 99);
        port.Respond(0xF3, 100, 100);
        port.Respond(0xF2, 80, 80);

        Result<Unit> result = Create(port).SetBatteryLimit(80);
        Check.True(!result.IsOk, "回读不一致应失败");
        Check.Equal("FC-6003", result.Error!.Code, "回读错误码");
    }

    [Test]
    public static void EcBattery_Disable_WritesZeroThresholdsWithoutEnable()
    {
        FakePortIo port = new();
        port.Respond(0xF1, 0x12, 1, 0);
        port.Respond(0xF1, 0x13, 80, 0);
        port.Respond(0xF1, 0x14, 100, 0);
        port.Respond(0xF3, 0, 0);
        port.Respond(0xF2, 0, 0);

        Result<Unit> result = Create(port).DisableBatteryLimit();
        Check.True(result.IsOk, $"关闭失败：{result.Error}");

        List<string> writes = port.Transactions.Select(t => $"{t.Command:X2}/{t.Parameter:X2}").ToList();
        int index = writes.IndexOf("F1/10");
        Check.True(index >= 0, "应发送 F1 10 关闭");
        Check.Equal("F3/00", writes[index + 1], "接着写上阈值 0");
        Check.Equal("F2/00", writes[index + 2], "接着写下阈值 0");
        Check.True(!writes.Skip(index).Take(5).Contains("F1/11"), "关闭不应发送启用");
    }

    [Test]
    public static void EcBattery_SetLimit_100DestroysLimit()
    {
        FakePortIo port = new();
        port.Respond(0xF1, 0x12, 1, 0);
        port.Respond(0xF1, 0x13, 80, 0);
        port.Respond(0xF1, 0x14, 100, 0);
        port.Respond(0xF3, 0, 0);
        port.Respond(0xF2, 0, 0);

        Result<Unit> result = Create(port).SetBatteryLimit(100);
        Check.True(result.IsOk, $"设置 100% 失败：{result.Error}");

        List<string> writes = port.Transactions.Select(t => $"{t.Command:X2}/{t.Parameter:X2}").ToList();
        Check.True(writes.Contains("F1/10"), "应发送 F1 10 关闭");
        Check.True(!writes.Contains("F1/11"), "100% 不应启用限充");
    }
}
