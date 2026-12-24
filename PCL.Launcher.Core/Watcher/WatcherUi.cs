using PCL.Core.Platform;

namespace PCL;

/// <summary>游戏日志级别。</summary>
public enum GameLogLevel
{
    Debug,
    Info,
    Warn,
    Error,
    Fatal
}

/// <summary>游戏监视器向 UI 层发出的通知。</summary>
public interface IWatcherUi
{
    void RefreshShutdownButton();
    void ExitApplication();
    void ShowApplication();
    void ShowHint(string text, NotificationType type = NotificationType.Info);
}

public static class WatcherUi
{
    public static IWatcherUi? Current => ApplicationRuntime.GetService<IWatcherUi>();
}
