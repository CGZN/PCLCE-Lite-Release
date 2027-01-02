using PCL.Core.App.Localization;
using PCL.UI.Controls;

namespace PCL.Views.Pages.Instance;

/// <summary>
///     实例总览顶部卡片展示的实例条目。
///     结构与实例选择页的版本条目一致（名称、描述、版本标签、图标），仅用于展示，不挂任何操作按钮。
/// </summary>
internal static class InstanceVersionItem
{
    private static readonly char[] LineSeparators = "\r\n\v\f\u0085\u2028\u2029".ToCharArray();

    /// <summary>
    ///     绑定实例描述。描述中的换行会让副文本折行并撑破列表项行高，因此统一折成单行。
    /// </summary>
    internal static void BindDescription(MyListItem item, Func<string> description)
    {
        LocalizedText.Bind(item, MyListItem.InfoProperty, DescriptionFactory(description));
    }

    /// <summary>
    ///     描述的取值工厂：把描述折成单行后再交给绑定。
    /// </summary>
    internal static Func<string> DescriptionFactory(Func<string> description)
    {
        return () => FormatDescription(description());
    }

    /// <summary>
    ///     把描述中的各类换行符折成单个空格，避免相邻词语被粘在一起。
    /// </summary>
    internal static string FormatDescription(string? text)
    {
        if (string.IsNullOrEmpty(text)) return string.Empty;
        if (!text.AsSpan().ContainsAny(LineSeparators)) return text;

        return string.Join(' ', text.Split(LineSeparators, StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries));
    }

    public static MyListItem Create(McInstance instance)
    {
        var item = new MyListItem
        {
            Title = instance.Name,
            Height = 42d,
            Tag = instance,
            Type = MyListItem.CheckType.Clickable
        };
        BindDescription(item, () => instance.Desc);

        var info = instance.Info;
        var tags = new List<string>
        {
            McInstanceInfo.GetVanillaNameDisplay(info.VanillaName)
        };
        if (info.HasForge)
            tags.Add($"Forge{McInstanceInfo.FormatVersion(info.Forge)}");
        else if (info.HasNeoForge)
            tags.Add($"NeoForge{McInstanceInfo.FormatVersion(info.NeoForge)}");
        else if (info.HasCleanroom)
            tags.Add($"Cleanroom{McInstanceInfo.FormatVersion(info.Cleanroom)}");
        else if (info.HasQuilt)
            tags.Add($"Quilt{McInstanceInfo.FormatVersion(info.Quilt)}");
        else if (info.HasFabric)
            tags.Add($"Fabric{McInstanceInfo.FormatVersion(info.Fabric)}");
        if (info.HasLiteLoader)
            tags.Add("LiteLoader");
        if (info.HasOptiFine)
            tags.Add($"OptiFine{McInstanceInfo.FormatVersion(info.OptiFine)}");
        item.PlainTags = tags;

        try
        {
            item.Logo = instance.Logo.EndsWith(Path.Combine("PCL", "Logo.png"))
                ? Path.Combine(instance.PathInstance, "PCL", "Logo.png")
                : McInstance.NormalizeLogoPath(instance.Logo) ?? instance.Logo;
        }
        catch (Exception ex)
        {
            LauncherCommon.Log(
                ex,
                Lang.Text("Select.Instance.Error.IconLoad"),
                LauncherLogLevel.Hint,
                userSummary: Lang.Text("Select.Instance.Error.IconLoad"));
            item.Logo = $"{LauncherPaths.ImageRoot}Blocks/RedstoneBlock.png";
        }

        return item;
    }
}