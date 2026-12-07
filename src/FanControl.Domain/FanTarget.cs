namespace FanControl.Domain;

/// <summary>
/// 控制目标来源：温度曲线或固定转速。
/// Engine 只依赖这个接口，因此“固定转速方案”复用同一条限幅、限速与安全链路。
/// </summary>
public interface ITargetRpmSource
{
    /// <summary>按温度给出期望转速；固定转速实现忽略该参数。</summary>
    int Evaluate(double celsius);
}

/// <summary>固定转速方案：忽略温度，始终返回同一目标（仍受 Engine 限幅与限速约束）。</summary>
public sealed class FixedRpmTarget : ITargetRpmSource
{
    public FixedRpmTarget(int rpm) => Rpm = rpm;

    public int Rpm { get; }

    public int Evaluate(double celsius) => Rpm;
}
