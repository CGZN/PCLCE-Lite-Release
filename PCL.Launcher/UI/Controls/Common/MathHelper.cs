namespace PCL.UI.Controls.Common;

/// <summary>
///     控件层使用的数值辅助方法：通道取整、按比例插值与范围限制。
/// </summary>
public static class MathHelper
{

    /// <summary>
    ///     把 value 限制在 min 与 max 之间。
    /// </summary>
    public static double MathClamp(double value, double min, double max)
    {
        return Math.Max(min, Math.Min(max, value));
    }
}