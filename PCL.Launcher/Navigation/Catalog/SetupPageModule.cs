using Microsoft.Extensions.DependencyInjection;
using PCL.Core.App;
using PCL.Views.Pages.Setup;
using PCL.Views.Shell;
using static PCL.Navigation.PageDescriptorFactory;

namespace PCL.Navigation.Catalog;

public sealed class SetupPageModule : IPageModule
{
    private static SubPageDescriptor[] SetupSubPages { get; } =
    [
        Sub(
            PageIds.Setup,
            SubPageIds.SetupLaunch,
            "Setup.Left.Item.Launch",
            "lucide/rocket",
            null,
            0,
            (sp, _) => ActivatorUtilities.CreateInstance<PageSetupLaunch>(sp),
            () => !Config.Preference.Hide.SetupLaunch,
            reset: "Setup.Left.Reset.Launch.Message"),
        Sub(
            PageIds.Setup,
            SubPageIds.SetupJava,
            "Setup.Left.Item.Java",
            "lucide/coffee",
            null,
            1,
            (sp, _) => ActivatorUtilities.CreateInstance<PageSetupJava>(sp),
            () => !Config.Preference.Hide.SetupJava,
            true),
        Sub(
            PageIds.Setup,
            SubPageIds.SetupGameManage,
            "Setup.Left.Item.GameManage",
            "lucide/book-marked",
            null,
            2,
            (sp, _) => ActivatorUtilities.CreateInstance<PageSetupGameManage>(sp),
            () => !Config.Preference.Hide.SetupGameManage,
            reset: "Setup.Left.Reset.GameManage.Message"),
        Sub(
            PageIds.Setup,
            SubPageIds.SetupUi,
            "Setup.Left.Item.Ui",
            "lucide/palette",
            null,
            3,
            (sp, _) => ActivatorUtilities.CreateInstance<PageSetupUI>(sp),
            () => !Config.Preference.Hide.SetupUi,
            reset: "Setup.Left.Reset.Ui.Message"),
        Sub(
            PageIds.Setup,
            SubPageIds.SetupLauncherLanguage,
            "Setup.Language.Title",
            "lucide/earth",
            null,
            4,
            (sp, _) => ActivatorUtilities.CreateInstance<PageSetupLauncherLanguage>(sp),
            () => !Config.Preference.Hide.SetupLauncherLanguage,
            reset: "Setup.Left.Reset.Language.Message"),
        Sub(
            PageIds.Setup,
            SubPageIds.SetupLauncherMisc,
            "Setup.Left.Item.Misc",
            "lucide/monitor-cog",
            null,
            5,
            (sp, _) => ActivatorUtilities.CreateInstance<PageSetupLauncherMisc>(sp),
            () => !Config.Preference.Hide.SetupLauncherMisc,
            reset: "Setup.Left.Reset.Misc.Message")
    ];

    public IReadOnlyList<PageDescriptor> Pages { get; } =
    [
        new(
            PageIds.Setup,
            "Main.Tab.Settings",
            "lucide/settings",
            MainTab.Setup,
            152d,
            SubPageIds.SetupLaunch,
            [],
            SetupSubPages,
            (sp, descriptor) => ActivatorUtilities.CreateInstance<PageSetupHost>(sp, descriptor))
    ];

    public IReadOnlyList<MainTabDescriptor> MainTabs { get; } =
    [
        new(
            MainTab.Setup,
            PageIds.Setup,
            "Main.Tab.Settings",
            "lucide/settings",
            2,
            1.1d)
        {
            IsVisible = () => HiddenFeatureState.ForceShow
                || !Config.Preference.Hide.PageSetup
        }
    ];
}
