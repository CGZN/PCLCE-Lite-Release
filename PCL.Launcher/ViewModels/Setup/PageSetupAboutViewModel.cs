using System.Collections.ObjectModel;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using CommunityToolkit.Mvvm.ComponentModel;
using PCL.Core.App;
using PCL.Core.App.Localization;
using PCL.Core.Logging;
using PCL.Core.UI.Dialogs;
using PCL.Core.UI.Hints;
using PCL.Core.ViewModel;
using PCL.Network;

namespace PCL;

/// <summary>设置页面「软件信息」页的视图模型。</summary>
public partial class PageSetupAboutViewModel : ViewModelBase
{
    private const string ContributorsApi =
        "https://api.github.com/repos/PCL-Community/PCL2-CE/contributors";

    [ObservableProperty] public partial bool ShowMcmod { get; set; } = true;

    public string AboutInfo => FormatVersionInfo();

    public ObservableCollection<GitHubContributor> Contributors { get; } = [];

    public IReadOnlyList<ThirdPartyLicenseModel> Licenses => Basics.Metadata.Licenses;

    public void Initialize()
    {
        ShowMcmod = Lang.IsChineseMainland;
    }

    public async Task LoadContributorsAsync()
    {
        List<GitHubContributor> contributors;
        try
        {
            contributors = await Task.Run(() => FetchContributorsAsync(CancellationToken.None));
        }
        catch (Exception ex)
        {
            var message = Lang.Text("Setup.About.Error.LoadContributorsFailed");
            LogWrapper.Warn(ex, message);
            HintService.Show(Hints.Error(message));
            return;
        }

        Contributors.Clear();
        foreach (var contributor in contributors)
            Contributors.Add(contributor);
    }

    public static void RotateCommunityLogo(object? sender)
    {
        if (sender is null) return;
        AnimationService.Run(
            new List<IAnimation>
            {
                new RotateTransformAnimation(sender, 360d)
            });
    }

    private static string FormatVersionInfo()
    {
        return Lang
            .Text("Setup.About.Version.Info")
            .Replace("%VERSION%", LauncherCommon.VersionBaseName)
            .Replace("%BRANCH%", LauncherCommon.VersionBranchName)
            .Replace("%COMMIT_HASH%", Basics.Metadata.Version.CommitDigest);
    }

    private static async Task<List<GitHubContributor>> FetchContributorsAsync(
        CancellationToken cancellationToken)
    {
        var json = await Requester.FetchJsonAsync(
            ContributorsApi,
            new RequestParam
            {
                Retries = 2,
                UseBrowserUserAgent = true
            });
        if (json is not JsonArray list)
            throw new InvalidOperationException(
                Lang.Text("Setup.About.Error.LoadContributorsFailed"));

        var result = new List<GitHubContributor>();
        foreach (var node in list)
        {
            if (node is not JsonObject contributor) continue;
            var login = contributor["login"]?.ToString();
            if (string.IsNullOrEmpty(login)) continue;
            result.Add(
                new GitHubContributor
                {
                    Login = login,
                    AvatarUrl = contributor["avatar_url"]?.ToString() ?? string.Empty,
                    HtmlUrl = contributor["html_url"]?.ToString() ?? string.Empty,
                    Contributions = int.TryParse(
                        contributor["contributions"]?.ToString(),
                        out var contributions)
                        ? contributions
                        : 0
                });
        }

        return result;
    }

    public sealed class GitHubContributor
    {
        [JsonPropertyName("login")] public string Login { get; init; } = string.Empty;

        [JsonPropertyName("avatar_url")] public string AvatarUrl { get; init; } = string.Empty;

        [JsonPropertyName("html_url")] public string HtmlUrl { get; init; } = string.Empty;

        [JsonPropertyName("contributions")] public int Contributions { get; init; }
    }
}