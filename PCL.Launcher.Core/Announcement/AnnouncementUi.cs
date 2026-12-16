using PCL.Core.Platform;

namespace PCL;

/// <summary>公告业务向 UI 层发出的通知。</summary>
public interface IAnnouncementUi
{
    int ShowMessageBox(
        string caption,
        string? title = null,
        string? button1 = null,
        string? button2 = "",
        string? button3 = "",
        bool isWarn = false,
        Action? button1Action = null,
        Action? button2Action = null,
        Action? button3Action = null);
}

public static class AnnouncementUi
{
    public static IAnnouncementUi? Current => ApplicationRuntime.GetService<IAnnouncementUi>();
}

/// <summary>公告按钮动作的处理者。</summary>
public interface IAnnouncementActionHandler
{
    void Execute(string command, string? parameter);
}

public static class AnnouncementActions
{
    public static IAnnouncementActionHandler? Current =>
        ApplicationRuntime.GetService<IAnnouncementActionHandler>();
}
