using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using FluentValidation;
using PCL.Core.App.Localization;
using PCL.Core.Utils.Exts;

namespace PCL.Core.Utils.Validate;

public class FileNameValidator : FileSystemValidator
{
    private bool? _isParentFolderExists;

    public FileNameValidator(
        string? parentFolder = null,
        bool ignoreCase = true,
        bool useMinecraftCharCheck = true,
        bool requireParentFolderExists = true)
    {
        UseMinecraftCharCheck = useMinecraftCharCheck;
        IgnoreCase = ignoreCase;
        ParentFolder = parentFolder;
        RequireParentFolderExists = requireParentFolderExists;
        _BuildRules();
    }

    public bool UseMinecraftCharCheck { get; set; }
    public bool IgnoreCase { get; set; }
    public string? ParentFolder { get; set; }
    public bool RequireParentFolderExists { get; set; }

    /// <summary>
    ///     获取首个校验错误消息，校验通过时返回 <c>null</c>。
    /// </summary>
    public static string? GetFirstError(string name)
    {
        return _GetNameErrors(name, true).FirstOrDefault();
    }

    private void _BuildRules()
    {
        RuleFor(x => x)
            .Custom((name, context) =>
            {
                foreach (var error in _GetNameErrors(name, UseMinecraftCharCheck))
                    context.AddFailure(error);
            })
            .Must(x =>
            {
                _isParentFolderExists = null;
                if (ParentFolder is null) return true;

                if (!Directory.Exists(ParentFolder))
                {
                    _isParentFolderExists = false;
                    return !RequireParentFolderExists;
                }

                var comparison = IgnoreCase
                    ? StringComparison.OrdinalIgnoreCase
                    : StringComparison.Ordinal;
                foreach (var file in new DirectoryInfo(ParentFolder).EnumerateFiles())
                    if (string.Equals(file.Name, x, comparison))
                        return false;
                return true;
            })
            .WithMessage(_ => _isParentFolderExists is not null
                ? Lang.Text("Common.Validate.FileName.ParentFolderMissing", ParentFolder)
                : Lang.Text("Common.Validate.FileName.Duplicate"));
    }

    private static IEnumerable<string> _GetNameErrors(string name, bool useMinecraftCharCheck)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            yield return Lang.Text("Common.Validate.Empty");
            yield break;
        }

        if (name.StartsWith(' '))
            yield return Lang.Text("Common.Validate.FileName.StartsWithSpace");
        if (name.EndsWith(' '))
            yield return Lang.Text("Common.Validate.FileName.EndsWithSpace");
        if (name.EndsWith('.'))
            yield return Lang.Text("Common.Validate.FileName.EndsWithDot");
        if (CheckInvalidStrings(name, useMinecraftCharCheck ? ["!;"] : []) is { } invalid)
            yield return Lang.Text("Common.Validate.FileName.InvalidChar", invalid);
        if (CheckReservedWord(name, []) is { } reserved)
            yield return Lang.Text("Common.Validate.FileName.ReservedWord", reserved);
        if (name.IsMatch(RegexPatterns.Ntfs83FileName))
            yield return Lang.Text("Common.Validate.FileName.SpecialFormat");
    }
}