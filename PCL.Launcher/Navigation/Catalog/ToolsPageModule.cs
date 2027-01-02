using Microsoft.Extensions.DependencyInjection;
using PCL.Core.App;
using PCL.Views.Pages.Tools;
using PCL.Views.Shell;
using static PCL.Navigation.PageDescriptorFactory;

namespace PCL.Navigation.Catalog;

public sealed class ToolsPageModule : IPageModule
{
    private static SubPageDescriptor[] ToolsSubPages { get; } =
    [
        Sub(
            PageIds.Tools,
            SubPageIds.ToolsTest,
            "Tools.Left.Utilities.Title",
            "lucide/tool-case",
            null,
            0,
            (sp, _) => ActivatorUtilities.CreateInstance<PageToolsTest>(sp),
            () => !Config.Preference.Hide.ToolsTest),
        Sub(
            PageIds.Tools,
            SubPageIds.ToolsExtra,
            "Tools.Left.Extra.Title",
            "lucide/puzzle",
            null,
            1,
            (sp, _) => ActivatorUtilities.CreateInstance<PageToolsExtra>(sp),
            () => !Config.Preference.Hide.ToolsExtra),
        Sub(
            PageIds.Tools,
            SubPageIds.ToolsAbout,
            "Tools.Left.Item.About",
            "lucide/info",
            null,
            2,
            (sp, _) => ActivatorUtilities.CreateInstance<PageToolsAbout>(sp),
            () => !Config.Preference.Hide.ToolsAbout),
        Sub(
            PageIds.Tools,
            SubPageIds.ToolsLog,
            "Tools.Left.Item.Log",
            "lucide/scroll-text",
            null,
            3,
            (sp, _) => ActivatorUtilities.CreateInstance<PageToolsLog>(sp),
            () => !Config.Preference.Hide.ToolsLog)
    ];

    public IReadOnlyList<PageDescriptor> Pages { get; } =
    [
        new(
            PageIds.Tools,
            "Main.Tab.Tools",
            "lucide/wrench",
            MainTab.Tools,
            150d,
            SubPageIds.ToolsTest,
            [],
            ToolsSubPages,
            (sp, descriptor) => ActivatorUtilities.CreateInstance<ToolsPageHost>(sp, descriptor))
    ];

    public IReadOnlyList<MainTabDescriptor> MainTabs { get; } =
    [
        new(
            MainTab.Tools,
            PageIds.Tools,
            "Main.Tab.Tools",
            "lucide/wrench",
            3)
        {
            IsVisible = () => HiddenFeatureState.ForceShow
                || !Config.Preference.Hide.PageTools
        }
    ];
}
