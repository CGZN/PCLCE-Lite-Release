using System;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using PCL.Core.Platform;

namespace PCL.Core.Test.Platform;

[TestClass]
public sealed class PlatformDetectorTest
{
    [TestMethod]
    public void EnsureSupportedAcceptsWindows()
    {
        PlatformDetector.EnsureSupported();
    }
}
