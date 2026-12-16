using System;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace PCL.Core.Test.Minecraft;

[TestClass]
public class FreeTypeUpgradeTest
{
    private const string LocalJson = """
    {
      "id": "1.20.5",
      "inheritsFrom": "parent",
      "mainClass": "net.minecraft.client.main.Main",
      "assetIndex": { "id": "17" },
      "downloads": { "client": { "sha1": "aaaa" } },
      "logging": { "client": { "file": { "id": "1.20.5" } } },
      "libraries": [
        { "name": "org.lwjgl:lwjgl-freetype:3.3.3", "downloads": { "artifact": { "path": "a" } } },
        { "name": "com.example:keep:1.0" },
        { "name": "org.lwjgl:lwjgl-freetype:3.3.3:natives-windows", "downloads": { "classifiers": {} } },
        { "name": "com.example:keep2:2.0" }
      ]
    }
    """;

    private const string OfficialJson = """
    {
      "id": "1.20.5",
      "libraries": [
        { "name": "com.example:keep:1.0" },
        {
          "name": "org.lwjgl:lwjgl-freetype:3.4.3",
          "downloads": {
            "artifact": { "path": "b" },
            "classifiers": { "natives-windows": { "path": "c" } }
          }
        },
        { "name": "org.lwjgl:lwjgl-freetype:3.4.3:natives-windows", "rules": [] },
        { "name": "org.lwjgl:lwjgl-freetype:3.4.3:natives-linux" }
      ]
    }
    """;

    [TestMethod]
    public void ReplacesOnlyFreeTypeEntriesAndKeepsEverythingElse()
    {
        var local = JsonNode.Parse(LocalJson)!.AsObject();
        var official = JsonNode.Parse(OfficialJson)!.AsObject();

        var updated = VersionJsonSync.BuildFreeTypeUpgrade(local, official, out var changes);

        Assert.IsNotNull(updated);
        Assert.HasCount(1, changes);
        StringAssert.Contains(changes[0], "3.3.3 → 3.4.3");

        var libraries = updated["libraries"]!.AsArray();
        Assert.HasCount(5, libraries);
        Assert.AreEqual("org.lwjgl:lwjgl-freetype:3.4.3", libraries[0]!["name"]!.GetValue<string>());
        Assert.AreEqual(
            "org.lwjgl:lwjgl-freetype:3.4.3:natives-windows",
            libraries[1]!["name"]!.GetValue<string>());
        Assert.AreEqual(
            "org.lwjgl:lwjgl-freetype:3.4.3:natives-linux",
            libraries[2]!["name"]!.GetValue<string>());
        Assert.AreEqual("com.example:keep:1.0", libraries[3]!["name"]!.GetValue<string>());
        Assert.AreEqual("com.example:keep2:2.0", libraries[4]!["name"]!.GetValue<string>());
        Assert.IsFalse(updated.ToJsonString().Contains("3.3.3", StringComparison.Ordinal));

        Assert.AreEqual("parent", updated["inheritsFrom"]!.GetValue<string>());
        Assert.AreEqual("17", updated["assetIndex"]!["id"]!.GetValue<string>());
        Assert.AreEqual("aaaa", updated["downloads"]!["client"]!["sha1"]!.GetValue<string>());
        Assert.AreEqual("1.20.5", updated["logging"]!["client"]!["file"]!["id"]!.GetValue<string>());

        // 纯函数不修改入参
        Assert.HasCount(4, local["libraries"]!.AsArray());
        Assert.IsTrue(local.ToJsonString().Contains("3.3.3", StringComparison.Ordinal));
    }

    [TestMethod]
    public void ReturnsNullWhenOfficialIsStillOutdated()
    {
        var local = JsonNode.Parse(LocalJson)!.AsObject();
        var official = JsonNode.Parse("""
        {
          "libraries": [
            { "name": "org.lwjgl:lwjgl-freetype:3.3.3" }
          ]
        }
        """)!.AsObject();

        Assert.IsNull(VersionJsonSync.BuildFreeTypeUpgrade(local, official, out var changes));
        Assert.IsEmpty(changes);
    }

    [TestMethod]
    public void ReturnsNullWhenLocalHasNoFreeType()
    {
        var local = JsonNode.Parse("""
        {
          "libraries": [
            { "name": "com.example:keep:1.0" }
          ]
        }
        """)!.AsObject();
        var official = JsonNode.Parse(OfficialJson)!.AsObject();

        Assert.IsNull(VersionJsonSync.BuildFreeTypeUpgrade(local, official, out _));
    }

    [TestMethod]
    public void ReturnsNullWhenLocalIsAlreadySafe()
    {
        var local = JsonNode.Parse("""
        {
          "libraries": [
            { "name": "org.lwjgl:lwjgl-freetype:3.4.1" },
            { "name": "org.lwjgl:lwjgl-freetype:3.4.1:natives-windows" }
          ]
        }
        """)!.AsObject();
        var official = JsonNode.Parse(OfficialJson)!.AsObject();

        Assert.IsNull(VersionJsonSync.BuildFreeTypeUpgrade(local, official, out _));
    }

    [TestMethod]
    public void ReturnsNullWhenOfficialHasNoFreeType()
    {
        var local = JsonNode.Parse(LocalJson)!.AsObject();
        var official = JsonNode.Parse("""
        {
          "libraries": [
            { "name": "com.example:keep:1.0" }
          ]
        }
        """)!.AsObject();

        Assert.IsNull(VersionJsonSync.BuildFreeTypeUpgrade(local, official, out _));
    }
}
