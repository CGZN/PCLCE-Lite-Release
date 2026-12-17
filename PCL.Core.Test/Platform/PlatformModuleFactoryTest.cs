using Microsoft.VisualStudio.TestTools.UnitTesting;
using PCL.Platform;

namespace PCL.Core.Test.Platform;

[TestClass]
public sealed class PlatformModuleFactoryTest
{
    [TestMethod]
    public void CreateReturnsPlatformModule()
    {
        Assert.IsNotNull(PlatformModuleFactory.Create());
    }
}
