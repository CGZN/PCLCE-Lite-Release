using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using FluentValidation;
using PCL.Core.App.Localization;
using PCL.Core.Utils.Exts;

namespace PCL.Core.Utils.Validate;

public class FolderPathValidator : FileSystemValidator
{
    public FolderPathValidator(bool useMinecraftCharCheck = true)
    {
        UseMinecraftCharCheck = useMinecraftCharCheck;
        _BuildRules();
    }

    public bool UseMinecraftCharCheck { get; set; }

    /// <summary>
    ///     获取首个校验错误消息，校验通过时返回 <c>null</c>。
    /// </summary>
    public static string? GetFirstError(string path)
    {
        if (_GetPathErrors(path).FirstOrDefault() is { } error) return error;
        foreach (var segment in _GetSubPaths(path))
            if (_GetSegmentErrors(segment, true).FirstOrDefault() is { } invalid)
                return invalid;
        return null;
    }

    private void _BuildRules()
    {
        RuleFor(x => x)
            .Custom((path, context) =>
            {
                foreach (var error in _GetPathErrors(path))
                    context.AddFailure(error);
            });

        RuleForEach(x => _GetSubPaths(x))
            .Configure(rule => rule.PropertyName = "PathSegments")
            .Custom((segment, context) =>
            {
                foreach (var error in _GetSegmentErrors(segment, UseMinecraftCharCheck))
                    context.AddFailure(error);
            });
    }

    private static IEnumerable<string> _GetPathErrors(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            yield return Lang.Text("Common.Validate.Empty");
            yield break;
        }

        if (path.EndsWith(' '))
            yield return Lang.Text("Common.Validate.FolderName.EndsWithSpace");
        if (path.EndsWith('.'))
            yield return Lang.Text("Common.Validate.FolderName.EndsWithDot");
    }

    private static IEnumerable<string> _GetSegmentErrors(string name, bool useMinecraftCharCheck)
    {
        if (string.IsNullOrWhiteSpace(name))
            yield return Lang.Text("Common.Validate.FolderPath.Malformed");
        if (name.StartsWith(' '))
            yield return Lang.Text("Common.Validate.FolderName.StartsWithSpace");
        if (name.EndsWith(' '))
            yield return Lang.Text("Common.Validate.FolderName.EndsWithSpace");
        if (name.EndsWith('.'))
            yield return Lang.Text("Common.Validate.FolderName.EndsWithDot");
        if (CheckInvalidStrings(name, useMinecraftCharCheck ? ["!;"] : []) is { } invalid)
            yield return Lang.Text("Common.Validate.FolderName.InvalidChar", invalid);
        if (CheckReservedWord(name, []) is { } reserved)
            yield return Lang.Text("Common.Validate.FolderName.ReservedWord", reserved);
        if (name.IsMatch(RegexPatterns.Ntfs83FileName))
            yield return Lang.Text("Common.Validate.FolderName.SpecialFormat");
    }

    private static string[] _GetSubPaths(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return [];

        var normalized = path.Replace('\\', '/').Replace('/', Path.DirectorySeparatorChar);
        if (normalized.Length >= 2 && char.IsLetter(normalized[0]) && normalized[1] == ':')
            normalized = normalized[2..];
        return normalized
            .TrimEnd(Path.DirectorySeparatorChar)
            .Split(Path.DirectorySeparatorChar, StringSplitOptions.RemoveEmptyEntries);
    }
}