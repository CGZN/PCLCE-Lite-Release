using Avalonia.Animation.Easings;

namespace PCL.Core.UI.Animation.Easings;

/// <summary>
///     以指定初速度开始的平滑结束曲线：原生缓动族没有等价实现，保留自造实现。
/// </summary>
public class FluentEaseOutWithInitial : Easing
{
    private readonly double _alpha;

    public FluentEaseOutWithInitial(
        double initialPixelPerSecond,
        double totalSecond,
        double totalDistance)
    {
        var v0Norm = initialPixelPerSecond * totalSecond / totalDistance;
        _alpha = Math.Max(0d, v0Norm - 1d);
    }

    public override double Ease(double progress)
    {
        var p = Math.Clamp(progress, 0d, 1d);
        return _alpha == 0d ? p : (_alpha + 1d) * p / (1d + _alpha * p);
    }
}
