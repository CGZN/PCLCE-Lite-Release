using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Threading;

namespace PCL.UI.SystemIntegration;

/// <summary>Windows 任务栏进度门面。</summary>
public static class TaskbarProgress
{
    private static TaskbarProgressState _lastState = TaskbarProgressState.None;
    private static double _lastProgress;

    internal static Window? MainWindow =>
        (Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)
        ?.MainWindow;

    public static void Update(TaskbarProgressState state, double progress)
    {
        if (!Dispatcher.UIThread.CheckAccess())
        {
            Dispatcher.UIThread.Post(() => Update(state, progress));
            return;
        }

        progress = Math.Clamp(progress, 0d, 1d);
        if (state == _lastState && Math.Abs(progress - _lastProgress) < 0.001d) return;
        _lastState = state;
        _lastProgress = progress;
        WindowsTaskbarProgress.Instance.Update(state, progress);
    }

    public static void SetThumbnailClip(Thickness margin)
    {
        WindowsTaskbarProgress.Instance.SetThumbnailClip(margin);
    }
}
