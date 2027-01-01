using FluentValidation;
using PCL.Core.App.Localization;
using PCL.Core.Utils.Exts;

namespace PCL.Core.Utils.Validate;

public class HttpAndUncValidator : AbstractValidator<string>
{
    public HttpAndUncValidator(bool allowNullOrEmpty = false)
    {
        AllowsNullOrEmpty = allowNullOrEmpty;
        _BuildRules();
    }

    public bool AllowsNullOrEmpty { get; set; }

    /// <summary>
    ///     获取首个校验错误消息，校验通过时返回 <c>null</c>。
    /// </summary>
    public static string? GetFirstError(string input)
    {
        return _IsValid(input, false) ? null : Lang.Text("Common.Validate.InvalidUrl");
    }

    private void _BuildRules()
    {
        RuleFor(x => x)
            .Must(x => _IsValid(x, AllowsNullOrEmpty))
            .WithMessage(_ => Lang.Text("Common.Validate.InvalidUrl"));
    }

    private static bool _IsValid(string input, bool allowNullOrEmpty)
    {
        return (allowNullOrEmpty && string.IsNullOrEmpty(input))
            || input.IsMatch(RegexPatterns.HttpUri)
            || input.IsMatch(RegexPatterns.UncPath);
    }
}