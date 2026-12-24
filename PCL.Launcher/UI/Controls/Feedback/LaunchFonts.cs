using Avalonia;
using Avalonia.Media;
using Avalonia.Threading;
using PCL.Core.App;
using PCL.Core.App.Configuration;
using PCL.Core.App.Localization;
using PCL.Core.Logging;
using PCL.Core.Platform;

namespace PCL.UI.Controls;

internal static class LaunchFonts
{
    public const string ApplicationFontKey = "LaunchFontFamily";
    internal const string EmbeddedFontUri = "avares://PCL.Launcher/Assets/Fonts#PCL English";

    private static readonly Dictionary<LocalizationFontProfile, string[]> Fallbacks = [];

    public static FontFamily Default => Build(null);

    /// <summary>
    ///     标题栏品牌文字字体。优先使用「等线」（DengXian），缺失时依次回退到雅黑与内嵌字体，
    ///     避免在没有该字体的系统上因字形创建失败而抛异常。
    /// </summary>
    public static FontFamily TitleBrandFont { get; } = BuildTitleBrandFont();

    private static FontFamily BuildTitleBrandFont()
    {
        try
        {
            return FontFamily.Parse($"DengXian, Microsoft YaHei UI, {EmbeddedFontUri}");
        }
        catch
        {
            return FontFamily.Default;
        }
    }

    public static void InstallGlobalFont()
    {
        if (Application.Current is not { } application) return;

        if (!Dispatcher.UIThread.CheckAccess())
        {
            Dispatcher.UIThread.Post(() =>
                application.Resources[ApplicationFontKey] = ForCurrentLanguage());
            return;
        }

        application.Resources[ApplicationFontKey] = ForCurrentLanguage();
    }

    /// <summary>按当前 UI 语言重新生成默认字体链，供语言切换后刷新。</summary>
    public static FontFamily ForCurrentLanguage()
    {
        var configured = ConfigService.IsInitialized ? Config.Preference.Font : string.Empty;
        return Build(configured);
    }

    internal static FontFamily BuildPreviewFont(string familyName)
    {
        // SystemFonts 返回的 FontFamily 带有 fonts:SystemFonts Key，直接使用会阻止缺字回退。
        return !IsFamilyName(familyName)
            ? Default
            : BuildFamily(LocalizationService.CurrentLanguage.FontProfile, familyName);
    }

    public static FontFamily BuildRepresentativeFontFamily(LocalizationLanguage language)
    {
        return BuildFamily(language.FontProfile, null);
    }

    /// <summary>生成字体链；<paramref name="customFontName" /> 为空时使用语言默认值。</summary>
    public static FontFamily Build(string? customFontName)
    {
        var custom = customFontName?.Trim();
        if (!string.IsNullOrEmpty(custom) && !IsAvailable(custom))
        {
            LogWrapper.Warn("UI", $"配置的字体不可用，已回退到默认字体：{custom}");
            custom = null;
        }

        return BuildFamily(LocalizationService.CurrentLanguage.FontProfile, custom);
    }

    private static bool IsFamilyName(string name)
    {
        return !string.IsNullOrWhiteSpace(name) && !name.Contains(',') && !name.Contains('#');
    }

    private static bool IsAvailable(string name)
    {
        if (!IsFamilyName(name)) return false;
        if (Application.Current is null) return true;
        try
        {
            return FontManager.Current.SystemFonts.TryGetGlyphTypeface(
                name,
                FontStyle.Normal,
                FontWeight.Normal,
                FontStretch.Normal,
                out _);
        }
        catch (Exception)
        {
            return false;
        }
    }

    private static FontFamily BuildFamily(LocalizationFontProfile profile, string? custom)
    {
        IEnumerable<string> families = GetFallbacks(profile);
        if (!string.IsNullOrEmpty(custom))
        {
            if (Application.Current is not null)
                SourceHanMetrics.Prepare(custom);
            families = families.Prepend(custom).Distinct(StringComparer.OrdinalIgnoreCase);
        }
        else if (profile != LocalizationFontProfile.Other)
        {
            families = families.Prepend(EmbeddedFontUri);
        }

        var chain = string.Join(", ", families);
        if (chain.Length == 0)
            return FontFamily.Default;

        try
        {
            return FontFamily.Parse(chain);
        }
        catch (Exception ex)
        {
            LogWrapper.Debug("UI", $"无法加载字体 {chain}：{ex.Message}");
            return FontFamily.Default;
        }
    }

    private static string[] GetFallbacks(LocalizationFontProfile profile)
    {
        var provider = ApplicationRuntime.GetService<IPlatformFontProvider>();
        if (provider is null)
            return [];
        if (Application.Current is null)
            return [.. provider.GetFallbackFamilies(profile)];
        lock (Fallbacks)
        {
            if (Fallbacks.TryGetValue(profile, out var cached)) return cached;
            var available = provider
                .GetFallbackFamilies(profile)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Where(IsAvailable)
                .ToArray();
            foreach (var family in available)
                SourceHanMetrics.Prepare(family);
            return Fallbacks[profile] = available;
        }
    }
}