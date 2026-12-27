using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;

namespace PCL.UI.Controls;

/// <summary>自绘滑块的数值区间语义，向 UIA/AT-SPI 暴露 RangeValue 能力。</summary>
public sealed class PclRangeValueAutomationPeer(
    Control owner,
    Func<double> value,
    Func<double> minimum,
    Func<double> maximum,
    Func<double>? smallChange = null,
    Func<double>? largeChange = null,
    Action<double>? setValue = null)
    : ControlAutomationPeer(owner), IRangeValueProvider
{
    public double Value => value();
    public double Minimum => minimum();
    public double Maximum => maximum();
    public double SmallChange => smallChange?.Invoke() ?? 1d;
    public double LargeChange => largeChange?.Invoke() ?? 10d;
    public bool IsReadOnly => setValue is null;

    public void SetValue(double value)
    {
        EnsureEnabled();
        setValue?.Invoke(value);
    }

    protected override string? GetNameCore()
    {
        var name = AutomationProperties.GetName(Owner);
        return !string.IsNullOrWhiteSpace(name) ? name : null;
    }

    protected override AutomationControlType GetAutomationControlTypeCore()
    {
        return AutomationControlType.Slider;
    }
}
