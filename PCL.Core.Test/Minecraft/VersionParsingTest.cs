using System;
using System.IO;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using PCL.Core.Utils;
using PCL.Text;

namespace PCL.Core.Test.Minecraft;

/// <summary>
/// Minecraft 实例版本号解析行为：与 pcl-aurora 的版本解析逻辑保持一致。
/// </summary>
[TestClass]
public class VersionParsingTest
{
    [TestMethod]
    public void Official1132JsonShouldNotUseAssetVersion()
    {
        using var env = new TestEnvironment(
            "1.13.2",
            """
            {
              "id": "1.13.2",
              "type": "release",
              "releaseTime": "2018-10-22T11:13:32+00:00",
              "assets": "1.13.1",
              "assetIndex": { "id": "1.13.1" },
              "arguments": { "game": [], "jvm": [] },
              "libraries": [],
              "downloads": {}
            }
            """);

        Assert.AreEqual("1.13.2", env.Instance.Info.VanillaName);
        Assert.IsTrue(env.Instance.Info.Reliable);
        Assert.AreEqual(new Version(13, 0, 2), env.Instance.Info.vanilla);
    }

    [TestMethod]
    public void ForgeArgumentsShouldProvideVanillaVersion()
    {
        using var forge = new TestEnvironment(
            "forge",
            """
            {
              "id": "custom",
              "type": "release",
              "releaseTime": "2018-10-22T11:13:32+00:00",
              "arguments": { "game": ["--fml.mcVersion", "1.12.2"] },
              "libraries": []
            }
            """);
        Assert.AreEqual("1.12.2", forge.Instance.Info.VanillaName);
    }

    [TestMethod]
    public void LibrariesShouldProvideVanillaVersionFromCoordinates()
    {
        AssertLibraryVersion("1.13.2", "net.minecraftforge:forge:1.13.2-25.0.219");
        AssertLibraryVersion("1.12.2", "optifine:OptiFine:1.12.2_HD_U_G5");
        AssertLibraryVersion("1.20.1", "net.fabricmc:intermediary:1.20.1");
    }

    [TestMethod]
    public void NameToVersionShouldMatchAuroraMappings()
    {
        Assert.AreEqual(new Version(13, 0, 2), McInstanceInfo.NameToVersion("1.13.2"));
        Assert.AreEqual(new Version(26, 1, 0), McInstanceInfo.NameToVersion("26.1-snapshot-1"));
        Assert.AreEqual(new Version(26, 1, 1), McInstanceInfo.NameToVersion("26w14a"));
        Assert.AreEqual(new Version(19, 0, 4), McInstanceInfo.NameToVersion("23w13a_or_b"));
        Assert.AreEqual(new Version(9, 0, 2), McInstanceInfo.NameToVersion("1.rv-pre1"));
        Assert.AreEqual(new Version(8, 0, 3), McInstanceInfo.NameToVersion("15w14a"));
        Assert.AreEqual(new Version(9999, 0, 0), McInstanceInfo.NameToVersion("Unknown"));
    }

    [TestMethod]
    public void RegexSeekWithOptionsShouldStartAtFirstCharacter()
    {
        Assert.AreEqual(
            "1.13.2",
            "1.13.2".RegexSeek(RegexPatterns.MinecraftJsonVersion, RegexOptions.IgnoreCase));
    }

    [TestMethod]
    public void OptiFineModFileNameShouldProvideVersion()
    {
        Assert.AreEqual("G5", McInstance.ParseOptiFineModVersion("OptiFine_1.12.2_HD_U_G5.jar"));
        Assert.AreEqual("G5_pre1", McInstance.ParseOptiFineModVersion("OptiFine_1.12.2_HD_U_G5_pre1.jar"));
        Assert.AreEqual("D3", McInstance.ParseOptiFineModVersion("optifine_1.8.0_hd_u_d3.jar"));
        Assert.AreEqual("HD_B3", McInstance.ParseOptiFineModVersion("OptiFine_1.7.10_HD_B3.jar"));
        Assert.IsNull(McInstance.ParseOptiFineModVersion("OptiFine_1.12.2.jar"));
        Assert.IsNull(McInstance.ParseOptiFineModVersion("HadEnoughItems_1.12.2-4.38.1.jar"));
    }

    [TestMethod]
    public void FindOptiFineModShouldScanModsFolder()
    {
        var mods = Path.Combine(Path.GetTempPath(), "pcl-optifine-mods-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(mods);
        try
        {
            File.WriteAllBytes(Path.Combine(mods, "HadEnoughItems_1.12.2-4.38.1.jar"), []);
            Assert.IsNull(McInstance.FindOptiFineModVersion(mods));
            File.WriteAllBytes(Path.Combine(mods, "OptiFine_1.12.2_HD_U_G5.jar"), []);
            Assert.AreEqual("G5", McInstance.FindOptiFineModVersion(mods));
        }
        finally
        {
            Directory.Delete(mods, true);
        }
    }

    private static void AssertLibraryVersion(string expected, string library)
    {
        using var env = new TestEnvironment(
            "library",
            $$"""
            {
              "id": "custom",
              "type": "release",
              "releaseTime": "2018-10-22T11:13:32+00:00",
              "libraries": ["{{library}}"]
            }
            """);
        Assert.AreEqual(expected, env.Instance.Info.VanillaName, library);
    }

    private sealed class TestEnvironment : IDisposable
    {
        public TestEnvironment(string name, string instanceJson)
        {
            Root = Path.Combine(Path.GetTempPath(), "pcl-version-test-" + Guid.NewGuid().ToString("N"));
            var instanceDirectory = Path.Combine(Root, "versions", name);
            Directory.CreateDirectory(instanceDirectory);
            File.WriteAllText(Path.Combine(instanceDirectory, name + ".json"), instanceJson);
            Instance = new McInstance(instanceDirectory);
        }

        public string Root { get; }

        public McInstance Instance { get; }

        public void Dispose()
        {
            try
            {
                if (Directory.Exists(Root))
                    Directory.Delete(Root, true);
            }
            catch
            {
                // 临时目录清理失败不影响测试结论
            }
        }
    }
}
