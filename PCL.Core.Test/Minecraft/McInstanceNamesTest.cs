using System;
using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace PCL.Core.Test;

[TestClass]
public class McInstanceNamesTest
{
    [TestMethod]
    public void TestGetAvailableNameWithoutFolder()
    {
        Assert.AreEqual("Minecraft", McInstanceNames.GetAvailableName(null, "Minecraft"));
        Assert.AreEqual("Minecraft", McInstanceNames.GetAvailableName("", "Minecraft"));
    }

    [TestMethod]
    public void TestGetAvailableNameWithMissingFolder()
    {
        var folder = Path.Combine(Path.GetTempPath(), "pcl-names-" + Guid.NewGuid().ToString("N"));
        Assert.AreEqual("Minecraft", McInstanceNames.GetAvailableName(folder, "Minecraft"));
    }

    [TestMethod]
    public void TestGetAvailableNameSkipsExistingInstances()
    {
        var folder = Path.Combine(Path.GetTempPath(), "pcl-names-" + Guid.NewGuid().ToString("N"));
        var versions = Path.Combine(folder, "versions");
        Directory.CreateDirectory(versions);
        try
        {
            Assert.AreEqual("Minecraft", McInstanceNames.GetAvailableName(folder, "Minecraft"));

            Directory.CreateDirectory(Path.Combine(versions, "Minecraft"));
            Assert.AreEqual("Minecraft (2)", McInstanceNames.GetAvailableName(folder, "Minecraft"));

            Directory.CreateDirectory(Path.Combine(versions, "Minecraft (2)"));
            Assert.AreEqual("Minecraft (3)", McInstanceNames.GetAvailableName(folder, "Minecraft"));
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }
}
