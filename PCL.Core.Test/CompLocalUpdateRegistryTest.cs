using System;
using System.IO;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace PCL.Core.Test;

// 同一目录的并发批量更新必须各自登记占用，全部结束前占用标记不得提前解除。
[TestClass]
public class CompLocalUpdateRegistryTest
{
    [TestMethod]
    public void TestConcurrentBeginKeepsOccupancyUntilAllReleased()
    {
        var path = _NewPath();
        try
        {
            Assert.IsFalse(CompLocalUpdateRegistry.IsUpdating(path));

            CompLocalUpdateRegistry.Begin(path);
            CompLocalUpdateRegistry.Begin(path);
            Assert.IsTrue(CompLocalUpdateRegistry.IsUpdating(path));

            CompLocalUpdateRegistry.End(path);
            Assert.IsTrue(CompLocalUpdateRegistry.IsUpdating(path));

            CompLocalUpdateRegistry.End(path);
            Assert.IsFalse(CompLocalUpdateRegistry.IsUpdating(path));
        }
        finally
        {
            CompLocalUpdateRegistry.End(path);
            CompLocalUpdateRegistry.End(path);
        }
    }

    [TestMethod]
    public void TestDifferentPathsAreIndependent()
    {
        var first = _NewPath();
        var second = _NewPath();
        try
        {
            CompLocalUpdateRegistry.Begin(first);
            Assert.IsTrue(CompLocalUpdateRegistry.IsUpdating(first));
            Assert.IsFalse(CompLocalUpdateRegistry.IsUpdating(second));
        }
        finally
        {
            CompLocalUpdateRegistry.End(first);
        }
    }

    [TestMethod]
    public void TestTrailingSeparatorIsNormalized()
    {
        var path = _NewPath();
        try
        {
            CompLocalUpdateRegistry.Begin(path + Path.DirectorySeparatorChar);
            Assert.IsTrue(CompLocalUpdateRegistry.IsUpdating(path));
        }
        finally
        {
            CompLocalUpdateRegistry.End(path);
        }
    }

    [TestMethod]
    public async Task TestRunBatchAsyncReleasesOccupancy()
    {
        var path = _NewPath();
        var updatingInside = false;

        await CompLocalUpdateRegistry.RunBatchAsync(path,
            () => updatingInside = CompLocalUpdateRegistry.IsUpdating(path));

        Assert.IsTrue(updatingInside);
        Assert.IsFalse(CompLocalUpdateRegistry.IsUpdating(path));
    }

    private static string _NewPath()
    {
        return Path.Combine(Path.GetTempPath(), "pcl-comp-" + Guid.NewGuid().ToString("N"));
    }
}
