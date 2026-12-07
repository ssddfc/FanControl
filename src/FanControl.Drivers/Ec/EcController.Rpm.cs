using FanControl.Abstractions;
using FanControl.Domain;

namespace FanControl.Drivers.Ec;

public sealed partial class EcController
{
    public Result<int> ReadRpm(int fan)
    {
        if (fan is not (0 or 1))
        {
            return Result<int>.Fail(Error(ErrorCodes.Fc2005, "风扇编号必须是 0 或 1", ErrorSeverity.Rejected));
        }

        byte lowCommand = fan == 0 ? (byte)0x18 : (byte)0x16;
        byte highCommand = fan == 0 ? (byte)0x19 : (byte)0x17;
        int? approximate = null;

        for (int attempt = 0; attempt < 3; attempt++)
        {
            Result<byte> before = Exchange(0xD5, highCommand, true);
            if (!before.IsOk)
            {
                return Result<int>.Fail(before.Error!);
            }

            Result<byte> low = Exchange(0xD5, lowCommand, true);
            if (!low.IsOk)
            {
                return Result<int>.Fail(low.Error!);
            }

            Result<byte> after = Exchange(0xD5, highCommand, true);
            if (!after.IsOk)
            {
                return Result<int>.Fail(after.Error!);
            }

            if (before.Value == after.Value)
            {
                return ToRpm(low.Value + (256 * after.Value));
            }

            if (Math.Abs(after.Value - before.Value) <= 1)
            {
                approximate = low.Value + (256 * after.Value);
            }
        }

        if (approximate.HasValue)
        {
            return ToRpm(approximate.Value);
        }

        return Result<int>.Fail(Error(ErrorCodes.Fc2004, "转速读数不一致，放弃本次采样"));
    }
    public Result<(byte Low, byte High)> ReadRpmBytes(int fan)
    {
        if (fan is not (0 or 1))
        {
            return Result<(byte Low, byte High)>.Fail(
                Error(ErrorCodes.Fc2005, "风扇编号必须是 0 或 1", ErrorSeverity.Rejected));
        }

        byte lowCommand = fan == 0 ? (byte)0x18 : (byte)0x16;
        byte highCommand = fan == 0 ? (byte)0x19 : (byte)0x17;

        Result<byte> low = Exchange(0xD5, lowCommand, true);
        if (!low.IsOk)
        {
            return Result<(byte Low, byte High)>.Fail(low.Error!);
        }

        Result<byte> high = Exchange(0xD5, highCommand, true);
        if (!high.IsOk)
        {
            return Result<(byte Low, byte High)>.Fail(high.Error!);
        }

        return Result<(byte Low, byte High)>.Ok((low.Value, high.Value));
    }
    private static Result<int> ToRpm(int count)
    {
        int? rpm = EcRpm.FromCount(count);
        return rpm is null
            ? Result<int>.Fail(Error(ErrorCodes.Fc2004, $"转速计数异常：{count}"))
            : Result<int>.Ok(rpm.Value);
    }
}
