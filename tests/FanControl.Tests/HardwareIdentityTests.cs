using FanControl.Drivers;

namespace FanControl.Tests;

public static class HardwareIdentityTests
{
    [Test]
    public static void Matches_AcceptsTargetMachine()
    {
        Check.True(HardwareIdentity.Matches("XINGYAO Series"), "XINGYAO 应通过");
        Check.True(HardwareIdentity.Matches("MECHREVO P916F-PTL"), "P916F 应通过");
        Check.True(HardwareIdentity.Matches("mechrevo"), "大小写不敏感");
    }

    [Test]
    public static void Matches_RejectsOtherMachines()
    {
        Check.True(!HardwareIdentity.Matches("Lenovo Legion 7"), "其他机型应拒绝");
        Check.True(!HardwareIdentity.Matches(""), "空值应拒绝");
        Check.True(!HardwareIdentity.Matches(null), "null 应拒绝");
    }
}
