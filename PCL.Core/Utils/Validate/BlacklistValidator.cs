using System.Collections.Generic;
using System.Linq;
using FluentValidation;
using PCL.Core.App.Localization;

namespace PCL.Core.Utils.Validate;

public class BlacklistValidator : AbstractValidator<string>
{
    public BlacklistValidator(List<string>? contains = null)
    {
        Blacklist = contains ?? [];
        _BuildRules();
    }

    public List<string> Blacklist { get; set; }

    /// <summary>
    ///     获取首个校验错误消息，校验通过时返回 <c>null</c>。
    /// </summary>
    public static string? GetFirstError(string text, IReadOnlyList<string> blacklist)
    {
        foreach (var item in blacklist)
            if (_GetError(text, item) is { } error)
                return error;
        return null;
    }

    private void _BuildRules()
    {
        RuleFor(x => x)
            .Custom((input, context) =>
            {
                foreach (var item in Blacklist)
                    if (_GetError(input, item) is { } error)
                        context.AddFailure(error);
            });
    }

    private static string? _GetError(string text, string item)
    {
        return text.Contains(item) ? Lang.Text("Common.Validate.Blacklisted", item) : null;
    }
}