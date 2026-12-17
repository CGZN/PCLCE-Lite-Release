using Microsoft.VisualStudio.TestTools.UnitTesting;
using PCL.Core.UI;

namespace PCL.Core.Test.Platform;

[TestClass]
public sealed class UiModuleFactoryTest
{
    [TestMethod]
    public void CreateReturnsUiModule()
    {
        Assert.IsNotNull(UiModuleFactory.Create());
    }
}
