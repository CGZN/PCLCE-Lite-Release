using System.Text;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;
using PCL.Core.App;
using PCL.Navigation;
using PCL.UI.Controls;

namespace PCL.Views.Pages.Launch;

/// <summary>
/// 启动页右栏：按“在主页显示‘你知道吗’”设置展示独立实现的“你知道吗”卡片，另带启动日志卡片。
/// </summary>
public partial class PageLaunchRight : MyPageRight, IRefreshable
{
    private readonly TextBlock _labLog;
    private readonly MyScrollViewer _panBack;
    private readonly StackPanel _panCustom;
    private readonly MyCard _panLog;
    private LaunchTriviaCard? _triviaCard;

    public PageLaunchRight()
    {
        InitializeComponent();
        Current = this;

        _panBack = this.FindControl<MyScrollViewer>("PanBack")!;
        _panCustom = this.FindControl<StackPanel>("PanCustom")!;
        _panLog = this.FindControl<MyCard>("PanLog")!;
        _labLog = this.FindControl<TextBlock>("LabLog")!;
        PanScroll = _panBack;

        _panLog.IsVisible = LauncherCommon.ModeDebug;

        Loaded += (_, _) =>
        {
            LauncherCommon.ModeDebugChanged -= OnModeDebugChanged;
            LauncherCommon.ModeDebugChanged += OnModeDebugChanged;
            OnModeDebugChanged(LauncherCommon.ModeDebug);
            _panBack.ScrollToHome();
            RefreshTriviaCard(true);
        };
        Unloaded += (_, _) =>
        {
            LauncherCommon.ModeDebugChanged -= OnModeDebugChanged;
        };
    }

    public static PageLaunchRight? Current { get; private set; }

    /// <inheritdoc />
    public void Refresh()
    {
        ForceRefresh();
    }

    private readonly StringBuilder _launchLog = new();
    private bool _logUpdatePending;

    public void AppendLaunchLog(string text)
    {
        lock (_launchLog)
        {
            _launchLog.Append(text);
            ScheduleLogUpdate();
        }
    }

    private void ScheduleLogUpdate()
    {
        if (_logUpdatePending) return;
        _logUpdatePending = true;
        Dispatcher.UIThread.Post(UpdateLog, DispatcherPriority.Background);
    }

    private void UpdateLog()
    {
        string text;
        lock (_launchLog)
        {
            _logUpdatePending = false;
            if (!_panLog.IsVisible) return;
            text = _launchLog.ToString();
        }

        _labLog.Text = text;
    }

    public void ClearLaunchLog()
    {
        lock (_launchLog)
        {
            _launchLog.Clear();
            ScheduleLogUpdate();
        }
    }

    public override void OnNavigatedTo(PageParameter? parameter)
    {
        RefreshTriviaCard(true);
    }

    public override void OnNavigatedFrom()
    {
    }

    public void ForceRefresh()
    {
        RefreshTriviaCard(true);
        _panBack.ScrollToHome();
    }

    private void OnModeDebugChanged(bool enabled)
    {
        if (!Dispatcher.UIThread.CheckAccess())
        {
            Dispatcher.UIThread.Post(() => OnModeDebugChanged(enabled));
            return;
        }

        _panLog.IsVisible = enabled;
        if (enabled) UpdateLog();
    }

    private void RefreshTriviaCard(bool refreshText)
    {
        if (!Config.Preference.ShowHomepageTrivia)
        {
            _panCustom.Children.Clear();
            _triviaCard = null;
            return;
        }

        if (_triviaCard is null)
        {
            _triviaCard = new LaunchTriviaCard(key => FindResource(key) as IBrush);
            _panCustom.Children.Clear();
            _panCustom.Children.Add(_triviaCard);
            return;
        }

        if (!_panCustom.Children.Contains(_triviaCard))
        {
            _panCustom.Children.Clear();
            _panCustom.Children.Add(_triviaCard);
        }

        if (refreshText)
            _triviaCard.RefreshText();
    }

    private object? FindResource(string key)
    {
        return this.TryFindResource(key, out var value) ? value : null;
    }
}
