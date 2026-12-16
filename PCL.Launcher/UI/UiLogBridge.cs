using PCL.Core.App.Localization;
using PCL.Core.Logging;
using PCL.Core.UI.Dialogs;
using PCL.Core.UI.Hints;

namespace PCL.UI;

/// <summary>将业务层日志等级映射到启动器的提示与弹窗。</summary>
internal static class UiLogBridge
{
    private static bool _installed;
    private static int _criticalTriggered;

    public static void Install()
    {
        if (_installed) return;
        _installed = true;
        LauncherCommon.UiLogHandler = Handle;
    }

    private static void Handle(
        Exception? exception,
        string text,
        LauncherLogLevel level,
        string? title,
        string? userSummary)
    {
        switch (level)
        {
            case LauncherLogLevel.Hint:
                HintService.Show(Hints.Error(userSummary ?? text));
                break;

            case LauncherLogLevel.Msgbox:
                _ShowErrorDialog(exception, text, userSummary, title, false);
                break;

            // 原先会引导用户提交反馈，反馈功能已移除，改为直接给出错误与日志导出提示。
            case LauncherLogLevel.Feedback:
                _ShowErrorDialog(exception, text, userSummary, title, true);
                break;

            case LauncherLogLevel.Critical:
                if (Interlocked.Exchange(ref _criticalTriggered, 1) != 0)
                {
                    Environment.Exit((int)LauncherCommon.ProcessReturnValues.Exception);
                    return;
                }

                _ShowErrorDialog(exception, text, userSummary, title, true);
                break;
        }
    }

    private static void _ShowErrorDialog(
        Exception? exception,
        string text,
        string? userSummary,
        string? title,
        bool withLogGuidance)
    {
        try
        {
            var message = userSummary ?? text;
            if (exception is not null && userSummary is null)
                message += Environment.NewLine + Environment.NewLine + exception.Message;

            if (withLogGuidance)
                message = Lang.Text("SystemDialog.Error.Message.WithLogExportGuidance", message);

            DialogService.Instance.ShowNotification(
                new TextDialogRequest
                {
                    Title = string.IsNullOrWhiteSpace(title)
                        ? Lang.Text("SystemDialog.Error.Unexpected.Title")
                        : title,
                    Content = message,
                    IsWarn = true
                });
        }
        catch (Exception ex)
        {
            LogWrapper.Warn(ex, "UI", "显示错误提示失败");
            HintService.Show(Hints.Error(userSummary ?? text));
        }
    }
}
