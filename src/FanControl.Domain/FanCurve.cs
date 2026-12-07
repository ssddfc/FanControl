using System;

namespace FanControl.Domain;

/// <summary>
/// 温度 → 目标转速曲线。线性插值，端点外取端点值；构造时校验排序与范围。
/// 只负责“期望转速”，不负责限幅与限速（分别由 FanLimits / FanRampLimiter 做）。
/// Domain 层不依赖 Abstractions，因此用 TryCreate + 错误文案，而不是 Result。
/// </summary>
public sealed class FanCurve : ITargetRpmSource
{
    public const double MinCelsius = 30.0;
    public const double MaxCelsius = 100.0;

    private readonly FanCurvePoint[] _points;

    private FanCurve(FanCurvePoint[] points) => _points = points;

    public static bool TryCreate(IEnumerable<FanCurvePoint> points, out FanCurve? curve, out string? error)
    {
        curve = null;
        error = null;

        if (points is null)
        {
            error = "曲线点为空";
            return false;
        }

        List<FanCurvePoint> sorted = points.OrderBy(p => p.Celsius).ToList();

        if (sorted.Count < 2)
        {
            error = "曲线至少需要 2 个点";
            return false;
        }

        for (int i = 0; i < sorted.Count; i++)
        {
            if (sorted[i].Celsius is < MinCelsius or > MaxCelsius)
            {
                error = $"温度点必须在 {MinCelsius}–{MaxCelsius} °C：{sorted[i].Celsius}";
                return false;
            }

            if (sorted[i].Rpm < 0)
            {
                error = $"转速不能为负：{sorted[i].Rpm}";
                return false;
            }

            if (i > 0 && sorted[i].Celsius <= sorted[i - 1].Celsius)
            {
                error = "温度点必须严格递增";
                return false;
            }
        }

        curve = new FanCurve(sorted.ToArray());
        return true;
    }

    public int Evaluate(double celsius)
    {
        if (celsius <= _points[0].Celsius)
        {
            return _points[0].Rpm;
        }

        if (celsius >= _points[^1].Celsius)
        {
            return _points[^1].Rpm;
        }

        for (int i = 1; i < _points.Length; i++)
        {
            if (celsius <= _points[i].Celsius)
            {
                FanCurvePoint left = _points[i - 1];
                FanCurvePoint right = _points[i];
                double ratio = (celsius - left.Celsius) / (right.Celsius - left.Celsius);
                return (int)Math.Round(left.Rpm + ((right.Rpm - left.Rpm) * ratio), MidpointRounding.AwayFromZero);
            }
        }

        return _points[^1].Rpm;
    }
}

/// <summary>限制转速变化率（RPM/秒），避免风扇突然拉满或骤降。</summary>
public sealed class FanRampLimiter
{
    private readonly int _maxStepPerSecond;
    private int _current = -1;

    public FanRampLimiter(int maxStepPerSecond = 800)
    {
        _maxStepPerSecond = Math.Max(1, maxStepPerSecond);
    }

    public int Current => _current;

    public void Reset(int rpm) => _current = rpm;

    public int Next(int targetRpm, double elapsedSeconds)
    {
        if (_current < 0)
        {
            _current = targetRpm;
            return _current;
        }

        double seconds = Math.Max(0.001, elapsedSeconds);
        int maxStep = Math.Max(1, (int)(_maxStepPerSecond * seconds));
        int delta = targetRpm - _current;

        if (delta > maxStep)
        {
            delta = maxStep;
        }
        else if (delta < -maxStep)
        {
            delta = -maxStep;
        }

        _current += delta;
        return _current;
    }
}
