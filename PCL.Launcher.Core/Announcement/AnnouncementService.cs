using PCL.Core.App;
using PCL.Core.App.Localization;
using PCL.Core.Utils;
using PCL.Network;

namespace PCL;

/// <summary>
///     公告服务：拉取社区公告接口的 announcement.json，并在启动时把未读公告展示一次。
///     该模块与启动器更新无关，仅使用公告数据源，不包含任何更新下载逻辑。
/// </summary>
public static class AnnouncementService
{
    /// <summary>公告数据源，按顺序尝试。</summary>
    private static readonly string[] _baseUrls =
    [
        "https://s3.pysio.online/pcl2-ce/",
        "https://staticassets.naids.com/resources/pclce/",
        "https://github.com/PCL-Community/PCL2_CE_Server/raw/main/"
    ];

    /// <summary>启动时加载线上公告的加载器。</summary>
    public static Loading.LoaderTask<int, int> Loader =
        new(
            Lang.Text("Announcement.Service"),
            _ => Load(),
            priority: ThreadPriority.BelowNormal);

    public static void Load()
    {
        // 关闭全部公告时无需拉取：公告数据源（含 staticassets.naids.com）按用户设置正常工作，
        // 此处仅遵循「关闭所有公告」的语义，不涉及任何域名层面的限制。
        if (States.System.AnnounceSolution > 1)
            return;

        var showedAnnounced = States
            .Hint.ShowedAnnouncements
            .Split("|".ToCharArray(), StringSplitOptions.RemoveEmptyEntries)
            .ToList();

        var announcement = _FetchAnnouncementList();
        if (announcement is null)
            return;

        var showAnnounce = (announcement.Content ?? [])
            .Where(x => x is not null && !showedAnnounced.Contains(x.Id))
            .ToList();

        LauncherCommon.Log("[System] 需要展示的公告数量：" + showAnnounce.Count);
        if (showAnnounce.Count == 0)
            return;

        LauncherCommon.RunInNewThread(() =>
        {
            foreach (var item in showAnnounce)
                AnnouncementUi.Current?.ShowMessageBox(
                    item.Detail,
                    item.Title,
                    item.Btn1 is null ? "" : item.Btn1.Text,
                    item.Btn2 is null ? "" : item.Btn2.Text,
                    Lang.Text("Common.Action.Close"),
                    button1Action: () =>
                    {
                        if (item.Btn1 is not null)
                            AnnouncementActions.Current?.Execute(
                                item.Btn1.Command,
                                item.Btn1.CommandParameter);
                    },
                    button2Action: () =>
                    {
                        if (item.Btn2 is not null)
                            AnnouncementActions.Current?.Execute(
                                item.Btn2.Command,
                                item.Btn2.CommandParameter);
                    });
        });

        showedAnnounced.AddRange(showAnnounce.Select(x => x.Id));
        showedAnnounced = [.. showedAnnounced.Distinct()];
        States.Hint.ShowedAnnouncements = showedAnnounced.Join("|");
    }

    /// <summary>依次尝试各个数据源获取公告数据，全部失败时返回 <see langword="null" />。</summary>
    private static VersionAnnouncementDataModel? _FetchAnnouncementList()
    {
        foreach (var baseUrl in _baseUrls)
        {
            try
            {
                var json = LauncherCommon.GetJson(
                    Requester.FetchString(
                        $"{baseUrl}apiv2/announcement.json",
                        RequestParam.WithRetry));
                if (json.ToObject<VersionAnnouncementDataModel>() is { Content: not null } model)
                    return model;
            }
            catch (Exception ex)
            {
                LauncherCommon.Log(ex, $"[System] 获取公告失败（{baseUrl}）");
            }
        }

        return null;
    }
}
