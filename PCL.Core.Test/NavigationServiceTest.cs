using Microsoft.VisualStudio.TestTools.UnitTesting;
using PCL.Navigation;

namespace PCL.Core.Test;

[TestClass]
public sealed class NavigationServiceTest
{
    [TestMethod]
    public void PageLocationComparesPageAndSubPage()
    {
        Assert.AreEqual(
            new PageLocation(PageIds.Tools, SubPageIds.ToolsLog),
            new PageLocation(PageIds.Tools, SubPageIds.ToolsLog));
        Assert.AreNotEqual(
            new PageLocation(PageIds.Tools, SubPageIds.ToolsLog),
            new PageLocation(PageIds.Setup, SubPageIds.SetupUi));
    }

    [TestMethod]
    public void NavigationServiceCurrentMatchesRouterDefault()
    {
        Assert.AreEqual(
            new PageLocation(PageIds.Launch, null),
            NavigationService.Instance.Current);
    }
}