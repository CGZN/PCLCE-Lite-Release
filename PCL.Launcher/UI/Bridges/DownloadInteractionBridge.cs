using System;
using System.Collections.Generic;
using System.Text.Json.Nodes;
using PCL.Core.App.Localization;
using PCL.Core.Minecraft;
using PCL.Core.UI.Dialogs;
using PCL.Core.Utils;
using PCL.Navigation;

namespace PCL.UI.Bridges;

/// <summary>下载过程的客户端更新提示：消息框 + 跳转下载页 + 打开更新日志。</summary>
public sealed class DownloadInteractionBridge : IDownloadUserInteraction
{
    public void ShowClientUpdateHint(string versionName, JsonObject json)
    {
        try
        {
            JsonNode? version = null;
            foreach (var token in json["versions"]?.AsArray() ?? [])
                if (token?["id"] is not null && token["id"]?.ToString() == versionName)
                {
                    version = token;
                    break;
                }

            if (version is null) return;
            var time = version["releaseTime"]?.ToObject<DateTime>() ?? DateTime.Now;
            var elapsed = DateTime.Now - time;
            var message =
                $"{Lang.Text("Minecraft.Update.NewVersion", versionName)}\r\n"
                + (elapsed.TotalDays > 1d
                    ? Lang.Text("Minecraft.Update.UpdateTime") + Lang.Date(time)
                    : Lang.Text("Minecraft.Update.UpdatedAt")
                    + Lang.TimeSpan(time - DateTime.Now));
            var request = BuildClientUpdateHintRequest(
                message,
                (DateTime.Now - time).TotalHours > 3d,
                () => OpenUpdateLog(version));
            var result = UiInteraction.MessageBlockingOnWorkerThread(request);
            if (result == 1)
            {
                var parameter = version as JsonObject
                    ?? (PageParameter)versionName;
                PageRouter.Navigate(
                    PageIds.Download,
                    SubPageIds.DownloadInstall,
                    parameter);
            }
        }
        catch (Exception ex)
        {
            LauncherCommon.Log(
                ex,
                Lang.Text("Minecraft.Error.UpdateNotify", versionName),
                LauncherLogLevel.Feedback,
                userSummary: Lang.Text("Minecraft.Error.UpdateNotify", versionName));
        }
    }

    /// <summary>
    /// 构建客户端更新提示的弹窗请求：主按钮为下载，末位按钮固定为取消（ESC 触发的是最后一个可见按钮），
    /// 更新日志挂在中间按钮，避免按 ESC 打开更新日志。
    /// </summary>
    internal static TextDialogRequest BuildClientUpdateHintRequest(
        string message,
        bool showUpdateLog,
        Action updateLogAction)
    {
        var buttons = new List<DialogButton>
        {
            DialogButton.Create(Lang.Text("Common.Action.Download"))
        };
        if (showUpdateLog)
            buttons.Add(DialogButton.Create(Lang.Text("Common.Action.UpdateLog"), updateLogAction));
        buttons.Add(DialogButton.Create(Lang.Text("Common.Action.Cancel")));
        return new TextDialogRequest
        {
            Title = Lang.Text("Minecraft.Update.Title"),
            Content = message,
            Buttons = DialogButtons.From([.. buttons])
        };
    }

    private static void OpenUpdateLog(JsonNode version)
    {
        var wikiName = McFormatter.GetWikiUrlSuffix(version["id"]?.ToString() ?? "");
        var wikiUrl = $"{McFormatter.GetWikiBaseUrl()}/{wikiName.TrimStart('/')}";
        UiInteraction.OpenWebsite(wikiUrl);
    }
}