using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Animation;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Media;
using AvaloniaAnimatable = Avalonia.Animation.Animatable;

namespace PCL.UI.Controls;

/// <summary>
///     按钮族（AN-3c）动画接线的共用辅助。
///     集中“是否播放动画”的判断：控件已加载、存在 TopLevel、未被页面切换抑制，
///     且动画服务未关闭（<see cref="AnimationService.Speed" /> &lt;= 0 时直接落到终值）。
///     颜色统一从核心 <c>ColorBrush*</c> 动态资源解析，
///     不在控件里写死颜色。
/// </summary>
internal static class ButtonAnimation
{
    /// <summary>动画总开关。</summary>
    internal static bool IsEnabled => AnimationService.IsEnabled;

    /// <summary>
    ///     各控件在自身模板中声明的原生过渡；停用过渡前先记录，便于恢复。
    /// </summary>
    private static readonly ConditionalWeakTable<Control, Transitions> _declaredTransitions = new();

    /// <summary>控件当前是否适合播放动画。</summary>
    internal static bool CanAnimate(Control control)
    {
        return IsEnabled
            && control.IsLoaded
            && TopLevel.GetTopLevel(control) is not null
            && !AnimationService.IsSuspended;
    }

    /// <summary>生成带控件编号的动画组名，避免同一控件的状态动画互相踩踏。</summary>
    internal static string Name(string prefix, int uuid)
    {
        return $"{prefix} {uuid}";
    }

    /// <summary>把资源键解析为可插值颜色；资源缺失或非纯色画刷时返回 <c>null</c>。</summary>
    internal static NColor? ThemeColor(StyledElement element, string key)
    {
        if (!element.TryFindResource(key, out var resource) || resource is null)
            return null;

        return resource switch
        {
            ISolidColorBrush brush => new NColor(brush.Color),
            Color color => new NColor(color),
            NColor color => color,
            _ => null
        };
    }

    /// <summary>
    ///     写入颜色的终值；过渡由控件模板声明的原生 <c>Transitions</c> 负责。
    /// </summary>
    internal static void ApplyColor(
        Control control,
        AvaloniaProperty property,
        string key,
        NColor? literal)
    {
        var target = literal ?? ThemeColor(control, key);
        if (target is null)
        {
            control.ClearValue(property);
            return;
        }

        control.SetValue(property, new SolidColorBrush((Color)target));
    }

    /// <summary>
    ///     启用或停用控件上的原生过渡：<paramref name="enabled" /> 为 <c>true</c> 时恢复模板声明的过渡，
    ///     为 <c>false</c> 时用空集合覆盖，保证「关动画即无过渡」。
    /// </summary>
    internal static void SetTransitionsEnabled(Control control, bool enabled)
    {
        if (enabled)
        {
            control.ClearValue(AvaloniaAnimatable.TransitionsProperty);
            if (_declaredTransitions.TryGetValue(control, out var declared))
                control.Transitions = declared;
            return;
        }

        if (!_declaredTransitions.TryGetValue(control, out var current))
        {
            current = control.GetValue(AvaloniaAnimatable.TransitionsProperty) ?? new Transitions();
            _declaredTransitions.AddOrUpdate(control, current);
        }

        control.Transitions = new Transitions();
    }

    /// <summary>读取控件当前的缩放比例（非 <see cref="ScaleTransform" /> 时按 1 处理）。</summary>
    internal static double CurrentScale(Visual visual)
    {
        return visual.RenderTransform is ScaleTransform transform ? transform.ScaleX : 1d;
    }

    /// <summary>直接设置控件缩放，供动画关闭时立即落到终值。</summary>
    internal static void SetScale(Visual visual, double scale)
    {
        visual.RenderTransformOrigin = RelativePoint.Center;
        if (visual.RenderTransform is ScaleTransform transform)
        {
            transform.ScaleX = scale;
            transform.ScaleY = scale;
            return;
        }

        visual.RenderTransform = new ScaleTransform(scale, scale);
    }

    /// <summary>以“目标值 - 当前值”的增量播放缩放动画；已到位时不做任何事。</summary>
    internal static void AnimateScale(
        Control control,
        double target,
        int time,
        string name,
        int delay = 0,
        Easing? ease = null)
    {
        if (!CanAnimate(control))
        {
            SetScale(control, target);
            return;
        }

        var delta = target - CurrentScale(control);
        if (Math.Abs(delta) < 0.0001d)
            return;

        control.RenderTransformOrigin = RelativePoint.Center;
        AnimationService.Run(
            new ScaleTransformAnimation(control, delta, time, delay, ease),
            name);
    }
}