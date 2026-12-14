using FanControl.Abstractions;
using FanControl.Domain;

namespace FanControl.Drivers.Ec;

/// <summary>
/// 电池充电阈值（PM2 厂商命令，P916F-PTL）。协议见 docs/HARDWARE.md §9：
/// 读 F1 12/13/14（启用/下限/上限），写 F1 10 关闭 → F3 上限 → F2 下限 → F1 11 启用。
/// 与风扇命令共用同一组 0x68/0x6C 端口与 EcGate 锁。
/// </summary>
public sealed partial class EcController
{
    private const byte BatteryCommand = 0xF1;
    private const byte BatteryDisable = 0x10;
    private const byte BatteryEnable = 0x11;
    private const byte BatteryReadEnabled = 0x12;
    private const byte BatteryReadLower = 0x13;
    private const byte BatteryReadUpper = 0x14;
    private const byte BatterySetLower = 0xF2;
    private const byte BatterySetUpper = 0xF3;
    private const byte BatteryMaxPercent = 100;

    /// <summary>读取 EC 中的充电阈值（只读，三个厂商命令都有返回）。</summary>
    public Result<BatteryChargeState> ReadBatteryLimit()
    {
        lock (EcGate)
        {
            Result<byte> enabled = Exchange(BatteryCommand, BatteryReadEnabled, expectsResponse: true);
            if (!enabled.IsOk)
            {
                return Result<BatteryChargeState>.Fail(enabled.Error!);
            }

            Result<byte> lower = Exchange(BatteryCommand, BatteryReadLower, expectsResponse: true);
            if (!lower.IsOk)
            {
                return Result<BatteryChargeState>.Fail(lower.Error!);
            }

            Result<byte> upper = Exchange(BatteryCommand, BatteryReadUpper, expectsResponse: true);
            if (!upper.IsOk)
            {
                return Result<BatteryChargeState>.Fail(upper.Error!);
            }

            if (enabled.Value > 1 || lower.Value > BatteryMaxPercent || upper.Value > BatteryMaxPercent)
            {
                return Result<BatteryChargeState>.Fail(Error(
                    ErrorCodes.Fc6001,
                    $"EC 返回的充电阈值异常：enabled={enabled.Value} lower={lower.Value} upper={upper.Value}"));
            }

            return Result<BatteryChargeState>.Ok(
                new BatteryChargeState(enabled.Value != 0, lower.Value, upper.Value));
        }
    }

    /// <summary>
    /// 设置停止充电阈值（80–100%）。100% 等价于关闭。
    /// 写前读原状态，写后回读比对；写入失败会尽力回滚到原状态。
    /// </summary>
    public Result<Unit> SetBatteryLimit(int percent)
    {
        if (!BatteryChargeRules.TryValidate(percent, out string? error))
        {
            return Result<Unit>.Fail(Error(ErrorCodes.Fc6004, error!, ErrorSeverity.Rejected));
        }

        if (percent >= BatteryChargeRules.OffPercent)
        {
            return DisableBatteryLimit();
        }

        lock (EcGate)
        {
            Result<BatteryChargeState> before = ReadBatteryLimit();
            if (before.IsOk
                && before.Value.Enabled
                && before.Value.LowerPercent == percent
                && before.Value.UpperPercent == BatteryMaxPercent)
            {
                return Result<Unit>.Ok(Unit.Value);
            }

            Result<Unit> written = WriteBatteryState(true, (byte)percent, BatteryMaxPercent);
            if (!written.IsOk)
            {
                if (before.IsOk)
                {
                    RestoreBatteryBestEffort(before.Value);
                }

                return written;
            }

            Result<BatteryChargeState> after = ReadBatteryLimit();
            if (!after.IsOk)
            {
                return Result<Unit>.Fail(after.Error!);
            }

            if (!after.Value.Enabled
                || after.Value.LowerPercent != percent
                || after.Value.UpperPercent != BatteryMaxPercent)
            {
                return Result<Unit>.Fail(Error(
                    ErrorCodes.Fc6003,
                    $"充电阈值回读不一致：enabled={after.Value.Enabled} lower={after.Value.LowerPercent} " +
                    $"upper={after.Value.UpperPercent}，期望 1/{percent}/{BatteryMaxPercent}"));
            }

            return Result<Unit>.Ok(Unit.Value);
        }
    }

    /// <summary>关闭上限：F1 10 + F3 0 + F2 0（不启用），与 open-revo 的“100%”写法一致。</summary>
    public Result<Unit> DisableBatteryLimit()
    {
        lock (EcGate)
        {
            Result<BatteryChargeState> before = ReadBatteryLimit();
            if (before.IsOk
                && !before.Value.Enabled
                && before.Value.LowerPercent == 0
                && before.Value.UpperPercent == 0)
            {
                return Result<Unit>.Ok(Unit.Value);
            }

            Result<Unit> written = WriteBatteryState(false, 0, 0);
            if (!written.IsOk)
            {
                return written;
            }

            Result<BatteryChargeState> after = ReadBatteryLimit();
            if (!after.IsOk)
            {
                return Result<Unit>.Fail(after.Error!);
            }

            if (after.Value.Enabled || after.Value.LowerPercent != 0 || after.Value.UpperPercent != 0)
            {
                return Result<Unit>.Fail(Error(
                    ErrorCodes.Fc6003,
                    $"关闭上限后回读不一致：enabled={after.Value.Enabled} lower={after.Value.LowerPercent} " +
                    $"upper={after.Value.UpperPercent}"));
            }

            return Result<Unit>.Ok(Unit.Value);
        }
    }

    private Result<Unit> WriteBatteryState(bool enabled, byte lower, byte upper)
    {
        Result<byte> disabled = Exchange(BatteryCommand, BatteryDisable, expectsResponse: false);
        if (!disabled.IsOk)
        {
            return Result<Unit>.Fail(disabled.Error!);
        }

        Result<byte> upperEcho = Exchange(BatterySetUpper, upper, expectsResponse: true);
        if (!upperEcho.IsOk)
        {
            return Result<Unit>.Fail(upperEcho.Error!);
        }

        if (upperEcho.Value != upper)
        {
            return Result<Unit>.Fail(Error(ErrorCodes.Fc6002, $"上限回显不一致：{upperEcho.Value} != {upper}"));
        }

        Result<byte> lowerEcho = Exchange(BatterySetLower, lower, expectsResponse: true);
        if (!lowerEcho.IsOk)
        {
            return Result<Unit>.Fail(lowerEcho.Error!);
        }

        if (lowerEcho.Value != lower)
        {
            return Result<Unit>.Fail(Error(ErrorCodes.Fc6002, $"下限回显不一致：{lowerEcho.Value} != {lower}"));
        }

        if (!enabled)
        {
            return Result<Unit>.Ok(Unit.Value);
        }

        Result<byte> enable = Exchange(BatteryCommand, BatteryEnable, expectsResponse: false);
        return enable.IsOk ? Result<Unit>.Ok(Unit.Value) : Result<Unit>.Fail(enable.Error!);
    }

    private void RestoreBatteryBestEffort(BatteryChargeState state)
    {
        try
        {
            WriteBatteryState(state.Enabled, (byte)state.LowerPercent, (byte)state.UpperPercent);
        }
        catch
        {
            // 回滚是尽力而为，原始错误更重要
        }
    }
}
