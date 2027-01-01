using System;
using FluentValidation;
using PCL.Core.App.Localization;

namespace PCL.Core.Utils.Validate;

public class IntValidator : AbstractValidator<string>
{
    private static readonly (Func<string, int, int, bool> Accepts, Func<int, int, string> Error)[]
        _Checks =
        [
            (static (text, _, _) => text.Length < 9,
                static (_, _) => Lang.Text("Common.Validate.Int.Unreasonable")),
            (static (text, _, _) => int.TryParse(text, out _),
                static (_, _) => Lang.Text("Common.Validate.Int.Invalid")),
            (static (text, max, _) => int.TryParse(text, out var value) && value <= max,
                static (max, _) => Lang.Text("Common.Validate.Int.Max", max)),
            (static (text, _, min) => int.TryParse(text, out var value) && value >= min,
                static (_, min) => Lang.Text("Common.Validate.Int.Min", min))
        ];

    public IntValidator(int max = int.MaxValue, int min = int.MinValue)
    {
        Max = max;
        Min = min;
        _BuildRules();
    }

    public int Max { get; set; }
    public int Min { get; set; }

    /// <summary>
    /// 获取首个校验错误消息，校验通过时返回 <c>null</c>。
    /// </summary>
    /// <param name="text">待校验文本</param>
    /// <param name="max">允许的最大值</param>
    /// <param name="min">允许的最小值</param>
    public static string? GetFirstError(string text, int max, int min)
    {
        foreach (var (accepts, error) in _Checks)
            if (!accepts(text, max, min))
                return error(max, min);
        return null;
    }

    private void _BuildRules()
    {
        var rule = RuleFor(x => x);
        foreach (var (accepts, error) in _Checks)
            rule.Must(x => accepts(x, Max, Min)).WithMessage(_ => error(Max, Min));
    }
}