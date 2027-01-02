using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Rendering.Composition;
using Avalonia.Rendering.Composition.Animations;
using PCL.Core.App;
using PCL.Core.App.IoC;
using PCL.Core.App.Localization;
using PCL.Core.Logging;
using PCL.Core.UI.Dialogs;
using PCL.Network;

namespace PCL.Views.Shell;

internal sealed class ExitFlow
{

    private readonly Window _window;
    private readonly Action _finishStartupAnimation;

    private bool _running;
    private bool _allowClose;
    private bool _shutdownStarted;

    /// <summary>退场动画时长。</summary>
    private static readonly TimeSpan ExitDuration = TimeSpan.FromMilliseconds(180);

    /// <summary>淡出起始进度：只保留末段淡出。</summary>
    private const float FadeStartProgress = 2f / 3f;

    /// <summary>等待单个合成帧的上限，超时视为合成线程停摆。</summary>
    private static readonly TimeSpan FrameTimeout = TimeSpan.FromMilliseconds(250);

    public ExitFlow(Window window, Action finishStartupAnimation)
    {
        _window = window;
        _finishStartupAnimation = finishStartupAnimation;
        window.Closing += OnClosing;
    }

    private async void OnClosing(object? sender, WindowClosingEventArgs e)
    {
        if (_allowClose || e.CloseReason == WindowCloseReason.OSShutdown) return;

        e.Cancel = true;
        if (_running) return;
        _running = true;

        try
        {
            if (!await ConfirmDownloadingTasksAsync())
            {
                _running = false;
                return;
            }

            _finishStartupAnimation();
            LogWrapper.Info("UI", "收到关闭指令");
            _window.IsHitTestVisible = false;
            await PlayCompositedExitAsync();
            FinishCustomExit();
        }
        catch (Exception ex)
        {
            LogWrapper.Error(ex, "UI", "退出流程出错，直接关闭程序");
            FinishCustomExit();
        }
    }

    private static async Task<bool> ConfirmDownloadingTasksAsync()
    {
        if (!NetFacade.HasDownloadingTask()) return true;

        var result = await DialogService.Instance.ShowAsync(
            new TextDialogRequest
            {
                Title = Lang.Text("Common.Dialog.Title"),
                Content = Lang.Text("Main.Exit.HasDownloadingTask"),
                Buttons = DialogButtons.OkCancel
            });
        if (result.Button != 1) return false;

        Basics.RunInNewThread(
            () =>
            {
                LogWrapper.Info("UI", "正在强行停止任务");
                foreach (var task in Loading.loaderTaskbar.ToList()) task.Abort();
            },
            "ExitAbortTasks");
        return true;
    }

    private async Task PlayCompositedExitAsync()
    {
        var duration = AnimationService.ScaleDuration(ExitDuration);
        if (duration == TimeSpan.Zero || !_window.IsVisible || _window.WindowState == WindowState.Minimized
            || _window.Content is not Control { IsLoaded: true } root
            || ElementComposition.GetElementVisual(root) is not { } visual)
            return;

        // 退场由合成线程驱动，不依赖 UI 帧或隐藏后的回调。
        var compositor = visual.Compositor;

        // 只用轴对齐变换：缩放与位移由合成线程直接变换已缓存的子树，代价最低；
        // 不做倾斜，避免非轴对齐矩阵破坏快路径、让文字与矢量每帧重采样。
        visual.CenterPoint = new Vector3D(root.Bounds.Width / 2d, root.Bounds.Height / 2d, 0d);
        var scale = compositor.CreateVector3DKeyFrameAnimation();
        scale.InsertKeyFrame(0f, new Vector3D(1d, 1d, 1d));
        scale.InsertKeyFrame(1f, new Vector3D(0.88d, 0.88d, 1d));
        Start(nameof(CompositionVisual.Scale), scale);

        var slide = compositor.CreateVector3DKeyFrameAnimation();
        slide.InsertKeyFrame(0f, default);
        slide.InsertKeyFrame(1f, new Vector3D(0d, 18d, 0d), new Avalonia.Animation.Easings.QuadraticEaseOut());
        Start(nameof(CompositionVisual.Translation), slide);

        // 淡出压到最后一段：整窗不透明度小于 1 需要离屏透明层，
        // 只在末段存在这段开销，其余时间只有轴对齐变换。
        var fade = compositor.CreateScalarKeyFrameAnimation();
        fade.InsertKeyFrame(FadeStartProgress, (float)visual.Opacity);
        fade.InsertKeyFrame(1f, 0f, new Avalonia.Animation.Easings.QuadraticEaseOut());
        Start(nameof(CompositionVisual.Opacity), fade);

        await WaitForExitAnimationAsync(compositor, duration);
        return;

        void Start(string property, KeyFrameAnimation animation)
        {
            animation.Duration = duration;
            animation.StopBehavior = AnimationStopBehavior.SetToFinalValue;
            visual.StartAnimation(property, animation);
        }
    }

    /// <summary>按合成帧推进等待退场动画播完。合成动画没有完成回调，只能以合成帧为节拍判断时间轴终点。</summary>
    private static async Task WaitForExitAnimationAsync(Compositor compositor, TimeSpan duration)
    {
        var clock = Stopwatch.StartNew();

        // 首帧到达即动画时间轴的起点。
        if (!await WaitForNextFrameAsync(compositor)) return;

        // 逐帧推进到时间轴终点便立即收尾：不再在帧等待之后叠加固定延时，
        // 避免机器卡顿时窗口在动画播完之后继续滞留。
        var start = clock.Elapsed;
        while (clock.Elapsed - start < duration)
        {
            if (!await WaitForNextFrameAsync(compositor)) return;
        }
    }

    /// <summary>等待下一个合成帧；超时说明合成线程停摆，交给调用方直接收尾。</summary>
    private static async Task<bool> WaitForNextFrameAsync(Compositor compositor)
    {
        try
        {
            await compositor.RequestCompositionBatchCommitAsync().Rendered.WaitAsync(FrameTimeout);
            return true;
        }
        catch (TimeoutException)
        {
            return false;
        }
    }

    private void FinishCustomExit()
    {
        try
        {
            if (_window.IsVisible) _window.Hide();
        }
        finally
        {
            ShutdownApplication();
        }
    }

    private void ShutdownApplication()
    {
        if (_shutdownStarted) return;
        _shutdownStarted = true;
        _allowClose = true;

        try
        {
            if (Lifecycle.CurrentState >= LifecycleState.Running)
            {
                Lifecycle.Shutdown();
                return;
            }
        }
        catch (Exception ex)
        {
            LogWrapper.Error(ex, "UI", "调用生命周期关闭失败，改用强制退出");
        }

        if (Application.Current?.ApplicationLifetime
            is IClassicDesktopStyleApplicationLifetime desktop)
            desktop.Shutdown();
        else
            Environment.Exit(0);
    }
}
