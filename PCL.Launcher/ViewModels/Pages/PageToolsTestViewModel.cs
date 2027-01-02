using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PCL.Core.App;
using PCL.Core.App.Localization;
using PCL.Core.Logging;
using PCL.Core.Platform;
using PCL.Core.UI.Dialogs;
using PCL.Core.UI.Hints;
using PCL.Core.ViewModel;
using PCL.Views.Pages.Tools;

namespace PCL;

/// <summary>测试工具页的视图模型：清理垃圾、今日人品、启动次数与创建快捷方式。</summary>
public partial class PageToolsTestViewModel : ViewModelBase
{
    public PageToolsTestViewModel()
    {
#if DEBUG
        CrashButtonVisible = true;
#endif
    }

    [ObservableProperty] public partial bool CleanEnabled { get; set; } = true;

    [ObservableProperty] public partial bool CrashButtonVisible { get; set; }

    [ObservableProperty] public partial bool LaunchCountEnabled { get; set; } = true;

    [ObservableProperty] public partial bool ShortcutEnabled { get; set; } = true;

    [RelayCommand]
    public static void Clean()
    {
        PageToolsTest.ClearTrash();
    }

    [RelayCommand]
    public static void ShowDailyFortune()
    {
        PageToolsTest.ShowDailyFortune();
    }

    [RelayCommand]
    public async Task ShowLaunchCountAsync()
    {
        LaunchCountEnabled = false;
        try
        {
            await Dialog.ShowAsync(
                new TextDialogRequest
                {
                    Title = Lang.Text("Tools.Test.LaunchCount.Title"),
                    Content =
                        Lang.Text("Tools.Test.LaunchCount.Message", States.System.LaunchCount),
                    Buttons = DialogButtons.Ok
                });
        }
        catch (Exception ex)
        {
            LauncherCommon.Log(
                ex,
                "显示启动次数失败",
                LauncherLogLevel.Feedback,
                userSummary: Lang.Text("Tools.Test.Error.OperationFailed"));
        }
        finally
        {
            LaunchCountEnabled = true;
        }
    }

    [RelayCommand]
    public async Task CreateShortcutAsync()
    {
        ShortcutEnabled = false;
        try
        {
            var target = Environment.ProcessPath;
            if (string.IsNullOrWhiteSpace(target))
            {
                HintService.Show(Hints.Error(Lang.Text("Tools.Test.Error.OperationFailed")));
                return;
            }

            var shortcuts = ApplicationRuntime.Current.Platform.Shortcuts;
            var extension = shortcuts.GetPreferredExtension(target);
            var shortcutName = Lang.Text("Tools.Test.Shortcut.FileName", extension);
            var desktopPath = shortcuts.GetDesktopPath(shortcutName);
            var startMenuPath = shortcuts.GetStartMenuPath(shortcutName);
            var desktopName = Lang.Text("Tools.Test.Shortcut.Desktop");
            var startName = Lang.Text("Tools.Test.Shortcut.StartMenu");

            var choice = (await Dialog.ShowAsync(
                new TextDialogRequest
                {
                    Title = Lang.Text("Tools.Test.Shortcut.SelectLocation"),
                    Content = Lang.Text(
                        "Tools.Test.Shortcut.ConfirmMessage",
                        desktopName,
                        desktopPath,
                        startName,
                        startMenuPath),
                    Buttons = DialogButtons.From(
                        DialogButton.Create(Lang.Text("Common.Action.Cancel")),
                        DialogButton.Create(desktopName),
                        DialogButton.Create(startName))
                })).Button;
            if (choice == 1)
                return;

            var shortcutPath = choice == 2 ? desktopPath : startMenuPath;
            var locationName = choice == 2 ? desktopName : startName;
            shortcuts.Create(
                shortcutPath,
                target,
                workingDirectory: AppContext.BaseDirectory,
                description: "PCL CE",
                icon: null);
            HintService.Show(Hints.Success(Lang.Text("Tools.Test.Shortcut.Created", locationName)));
        }
        catch (Exception ex)
        {
            LogWrapper.Error(ex, "Tools", "创建快捷方式失败");
            HintService.Show(Hints.Error(Lang.Text("Tools.Test.Error.OperationFailed")));
        }
        finally
        {
            ShortcutEnabled = true;
        }
    }

    [RelayCommand]
    public static void Crash()
    {
        throw new InvalidOperationException(Lang.Text("Tools.Test.Crash.ManualCrash"));
    }
}
