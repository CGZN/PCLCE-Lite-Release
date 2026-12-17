using Microsoft.VisualStudio.TestTools.UnitTesting;
using PCL.Core.Utils.OS;

namespace PCL.Core.Test;

[TestClass]
public class KernelInteropTest
{
    [TestMethod]
    public void PhysicalMemoryShouldBeAvailable()
    {
        var (total, available) = KernelInterop.GetPhysicalMemoryBytes();

        Assert.IsGreaterThan(0UL, total, "总物理内存应大于 0");
        Assert.IsLessThanOrEqualTo(total, available, "可用物理内存不应大于总物理内存");
        Assert.IsLessThanOrEqualTo(total, KernelInterop.GetAvailablePhysicalMemoryBytes());
        var load = KernelInterop.GetMemoryLoadPercent();
        Assert.IsTrue(load is >= 0d and <= 100d, $"内存占用百分比越界：{load}");
    }
}
