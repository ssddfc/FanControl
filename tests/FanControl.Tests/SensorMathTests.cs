using FanControl.Abstractions;
using FanControl.Domain;

namespace FanControl.Tests;

public static class SensorMathTests
{
    [Test]
    public static void CpuTemperature_ComputesTjmaxMinusReadout()
    {
        ulong therm = 40UL << 16;
        ulong target = 100UL << 16;
        Check.Close(60.0, CpuTemperature.FromMsr(therm, target) ?? double.NaN, 0.001, "100 - 40 = 60");
    }

    [Test]
    public static void CpuTemperature_FallsBackWhenTjmaxInvalid()
    {
        ulong therm = 30UL << 16;
        ulong target = 0;
        Check.Close(70.0, CpuTemperature.FromMsr(therm, target) ?? double.NaN, 0.001, "TjMax 无效时回退 100");
    }

    [Test]
    public static void CpuTemperature_OutOfRange_ReturnsNull()
    {
        ulong therm = 127UL << 16;
        ulong target = 100UL << 16;
        Check.True(CpuTemperature.FromMsr(therm, target) is null, "负温度应判为异常");
    }

    [Test]
    public static void EcRpm_UsesRawValueAsRpm()
    {
        Check.Equal(0, EcRpm.FromCount(0), "0 表示停转");
        Check.Equal(1868, EcRpm.FromCount(1868), "本机 EC 直接返回 RPM");
    }

    [Test]
    public static void EcRpm_RejectsImplausibleValue()
    {
        Check.True(EcRpm.FromCount(20_000) is null, "超过 16000 应判为通信异常");
    }

    [Test]
    public static void EcDuty_ClampsToValidRange()
    {
        Check.Equal(15, EcDuty.Clamp(0), "低于下限");
        Check.Equal(193, EcDuty.Clamp(255), "高于上限");
        Check.Equal(120, EcDuty.Clamp(120), "范围内不变");
    }

    [Test]
    public static void Result_CarriesValueOrError()
    {
        Result<int> ok = Result<int>.Ok(42);
        Check.True(ok.IsOk && ok.Value == 42, "成功结果应带值");

        Result<int> fail = Result<int>.Fail(new AppError("FC-0001", ErrorSeverity.Rejected, "测试错误"));
        Check.True(!fail.IsOk && fail.Error!.Code == "FC-0001", "失败结果应带错误码");
    }
}
