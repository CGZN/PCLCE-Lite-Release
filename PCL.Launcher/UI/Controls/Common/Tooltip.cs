using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Threading;

namespace PCL.UI.Controls;

/// <summary>
///     提示辅助：基于原生 <see cref="ToolTip" /> 控件。
///     负责文本被截断时自动挂提示、点击时关闭已展开的提示，以及滚动时收起提示。
/// </summary>
public static class Tooltip
{
    private static bool _enabled;
    private static Control? _openTarget;

    /// <summary>启用提示服务：跟踪提示的展开目标，并在点击时关闭提示。</summary>
    public static void Enable()
    {
        if (_enabled)
            return;

        _enabled = true;

        ToolTip.ToolTipOpeningEvent.AddClassHandler<Control>(
            (sender, _) => _openTarget = sender as Control,
            RoutingStrategies.Direct | RoutingStrategies.Bubble,
            true);
        InputElement.PointerPressedEvent.AddClassHandler<InputElement>(
            (_, _) => Dismiss(),
            RoutingStrategies.Tunnel | RoutingStrategies.Bubble,
            true);
    }

    /// <summary>关闭当前展开的提示。</summary>
    public static void Dismiss()
    {
        if (_openTarget is not { } target)
            return;

        _openTarget = null;
        if (ToolTip.GetIsOpen(target))
            ToolTip.SetIsOpen(target, false);
    }

    /// <summary>文本被截断时把完整文本作为提示挂上；未截断时不显示提示。</summary>
    public static void ShowWhenTrimmed(TextBlock label)
    {
        label.IsHitTestVisible = true;
        label.Background = Brushes.Transparent;
        ToolTip.SetPlacement(label, PlacementMode.Bottom);
        label.Loaded += (_, _) => Update();
        label.SizeChanged += (_, _) => Update();
        label.PropertyChanged += (_, e) =>
        {
            if (e.Property == TextBlock.TextProperty && label.IsLoaded)
                Dispatcher.UIThread.Post(Update, DispatcherPriority.Loaded);
        };
        if (label.IsLoaded)
            Update();

        void Update()
        {
            var tip = label.Bounds.Width > 0d
                && label.TextLayout.TextLines.Any(line => line.HasCollapsed)
                    ? label.Text
                    : null;
            if (Equals(ToolTip.GetTip(label), tip))
                return;
            ToolTip.SetTip(label, tip);
        }
    }
}
