using FanControl.Abstractions;
using FanControl.Domain;

namespace FanControl.Tests;

public static class PowerLimitTests
{
    [Test]
    public static void PowerLimit_ValidCombination_IsAccepted()
    {
        Check.True(
            PowerLimitRules.TryValidate(new PowerLimit(30, 38, 8), out string? error),
            error ?? "30/38/8 应通过");
    }

    [Test]
    public static void PowerLimit_Pl2BelowPl1_IsRejected()
    {
        Check.True(
            !PowerLimitRules.TryValidate(new PowerLimit(30, 25, 8), out string? error) && error is not null,
            "PL2 < PL1 应被拒绝");
    }

    [Test]
    public static void PowerLimit_HighPl2WithLongWindow_IsRejected()
    {
        Check.True(
            !PowerLimitRules.TryValidate(new PowerLimit(30, 50, 16), out string? error) && error is not null,
            "PL2>45 且时间窗 16s 应被拒绝");
    }

    [Test]
    public static void PowerLimit_HighPl1AndPl2_IsRejected()
    {
        Check.True(
            !PowerLimitRules.TryValidate(new PowerLimit(36, 46, 8), out string? error) && error is not null,
            "PL1>35 且 PL2>45 应被拒绝");
    }

    [Test]
    public static void PowerLimit_OutOfRange_IsRejected()
    {
        Check.True(!PowerLimitRules.TryValidate(new PowerLimit(40, 45, 8), out _), "PL1 40 超上限");
        Check.True(!PowerLimitRules.TryValidate(new PowerLimit(30, 60, 8), out _), "PL2 60 超上限");
    }

    [Test]
    public static void PowerLimit_NearestEncodableSeconds()
    {
        Check.Equal(4, PowerLimitRules.NearestEncodableSeconds(5), "5 → 4");
        Check.Equal(16, PowerLimitRules.NearestEncodableSeconds(14), "14 → 16");
        Check.Equal(8, PowerLimitRules.NearestEncodableSeconds(8), "8 → 8");
    }

    [Test]
    public static void PowerLimitMsr_RoundTrips()
    {
        ulong composed = PowerLimitMsr.Compose(0, new PowerLimit(30, 38, 8));
        PowerLimitState state = PowerLimitMsr.Decode(composed);

        Check.Close(30, state.Pl1Watts, 0.01, "PL1 往返");
        Check.Close(38, state.Pl2Watts, 0.01, "PL2 往返");
        Check.Close(8, state.DurationSeconds, 0.01, "时间窗往返");
    }

    [Test]
    public static void PowerLimitMsr_PreservesUnrelatedBits()
    {
        const ulong marker = 1UL << 63;
        ulong composed = PowerLimitMsr.Compose(marker, new PowerLimit(20, 30, 4));
        Check.True((composed & marker) != 0, "应保留 bit63");
    }
}
