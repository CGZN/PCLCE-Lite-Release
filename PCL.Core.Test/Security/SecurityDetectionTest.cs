using System;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace PCL.Core.Test.Security;

/// <summary>
/// 版本探测工具的单元测试：版本号解析与库坐标匹配。
/// </summary>
[TestClass]
public class SecurityDetectionTest
{
    [TestMethod]
    public void TryParseVersionShouldParsePlainAndPatchedVersions()
    {
        Assert.IsTrue(SecurityDetection.TryParseVersion("2.8.1", out var plain));
        Assert.AreEqual(new Version(2, 8, 1), plain);

        Assert.IsTrue(SecurityDetection.TryParseVersion("3.4.3-mojang-2.15.0", out var patched));
        Assert.AreEqual(new Version(3, 4, 3), patched);

        Assert.IsTrue(SecurityDetection.TryParseVersion("3.4.1-mojang-2.15.0.3", out var patchedLong));
        Assert.AreEqual(new Version(3, 4, 1), patchedLong);

        Assert.IsTrue(SecurityDetection.TryParseVersion("2.10", out var twoParts));
        Assert.AreEqual(new Version(2, 10, 0), twoParts);

        Assert.IsTrue(SecurityDetection.TryParseVersion("2", out var onePart));
        Assert.AreEqual(new Version(2, 0, 0), onePart);
    }

    [TestMethod]
    public void TryParseVersionShouldRejectInvalidInput()
    {
        foreach (var raw in new[] { null, "", "   ", "abc", "x.y.z", "-mojang-" })
        {
            Assert.IsFalse(
                SecurityDetection.TryParseVersion(raw, out _),
                $"应拒绝无法解析的版本号：{raw ?? "<null>"}");
        }
    }

    [TestMethod]
    public void GetLibraryVersionShouldMatchCoordinateAndSkipMalformedEntries()
    {
        var libraries = new[]
        {
            Token(null),
            Token(""),
            Token("bad"),
            Token("org.lwjgl"),
            Token("org.apache.logging.log4j:log4j-core:2.8.1"),
            Token("ORG.LWJGL:lwjgl-freetype:3.4.3-mojang-2.15.0:natives-windows")
        };

        Assert.AreEqual(
            "2.8.1",
            SecurityDetection.GetLibraryVersion(libraries, "org.apache.logging.log4j", "log4j-core"));
        Assert.AreEqual(
            "3.4.3-mojang-2.15.0",
            SecurityDetection.GetLibraryVersion(libraries, "org.lwjgl", "lwjgl-freetype"));
        Assert.AreEqual(
            "3.4.3-mojang-2.15.0",
            SecurityDetection.GetPatchedLibraryVersion(libraries, "org.lwjgl", "lwjgl-freetype"));
        Assert.IsNull(
            SecurityDetection.GetLibraryVersion(libraries, "org.lwjgl", "lwjgl-freetype-missing"));
        Assert.IsNull(
            SecurityDetection.GetLibraryVersion(Array.Empty<Libraries.McLibToken>(), "org.lwjgl", "lwjgl-freetype"));
    }

    [TestMethod]
    public void GetLibraryVersionShouldReturnFirstDeclarationAndPatchedShouldScanAll()
    {
        var libraries = new[]
        {
            Token("org.lwjgl:lwjgl-freetype:3.3.3"),
            Token("org.lwjgl:lwjgl-freetype:3.4.3-mojang-2.15.0:natives-windows")
        };

        Assert.AreEqual(
            "3.3.3",
            SecurityDetection.GetLibraryVersion(libraries, "org.lwjgl", "lwjgl-freetype"));
        Assert.AreEqual(
            "3.4.3-mojang-2.15.0",
            SecurityDetection.GetPatchedLibraryVersion(libraries, "org.lwjgl", "lwjgl-freetype"));

        var caseInsensitiveSuffix = new[] { Token("org.lwjgl:lwjgl-freetype:3.4.3-MOJANG-2.15.0") };
        Assert.AreEqual(
            "3.4.3-MOJANG-2.15.0",
            SecurityDetection.GetPatchedLibraryVersion(caseInsensitiveSuffix, "org.lwjgl", "lwjgl-freetype"));
    }

    private static Libraries.McLibToken Token(string? name)
    {
        return new Libraries.McLibToken { OriginalName = name! };
    }
}
