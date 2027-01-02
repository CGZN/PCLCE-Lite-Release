using Microsoft.VisualStudio.TestTools.UnitTesting;
using PCL.Views.Pages.Instance;

namespace PCL.Core.Test.UI;

[TestClass]
public sealed class InstanceVersionItemDescriptionTest
{
    [TestMethod]
    [DataRow("Fabric 1.21", "Fabric 1.21")]
    [DataRow("First\r\nSecond", "First Second")]
    [DataRow("First\nSecond", "First Second")]
    [DataRow("First\rSecond", "First Second")]
    [DataRow("First \n Second", "First Second")]
    [DataRow("First\r\n\r\nSecond", "First Second")]
    [DataRow("\u4e00\u8d77\u63a2\u7d22\n\u65b9\u5757\u4e16\u754c", "\u4e00\u8d77\u63a2\u7d22 \u65b9\u5757\u4e16\u754c")]
    [DataRow("\r\n", "")]
    [DataRow("First\u0085Second", "First Second")]
    [DataRow("First\u2028Second", "First Second")]
    [DataRow("First\u2029Second", "First Second")]
    [DataRow("First\v\fSecond", "First Second")]
    [DataRow("", "")]
    [DataRow(null, "")]
    public void DescriptionIsFoldedIntoSingleLine(string? description, string expected)
    {
        Assert.AreEqual(expected, InstanceVersionItem.FormatDescription(description));
    }

    [TestMethod]
    public void DescriptionWithoutLineBreakIsUnchanged()
    {
        const string text = "  Fabric 1.21  ";
        Assert.AreEqual(text, InstanceVersionItem.FormatDescription(text));
    }

    [TestMethod]
    public void BoundDescriptionFoldsLineBreaksIntoSpaces()
    {
        var factory = InstanceVersionItem.DescriptionFactory(() => "First\r\nSecond");
        Assert.AreEqual("First Second", factory());
    }

    [TestMethod]
    public void BoundDescriptionIsReevaluatedOnEachRead()
    {
        var description = "First";
        var factory = InstanceVersionItem.DescriptionFactory(() => description);

        Assert.AreEqual("First", factory());

        description = "Second\nThird";
        Assert.AreEqual("Second Third", factory());
    }
}
