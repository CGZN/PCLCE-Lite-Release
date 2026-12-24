using System;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace PCL.Core.Test.Minecraft;

[TestClass]
public class VersionJsonSyncTest
{
    private const string LocalJson = """
    {
      "id": "1.21.1",
      "mainClass": "net.minecraft.client.main.Main",
      "assetIndex": { "id": "17", "sha1": "1111111111111111", "size": 100, "totalSize": 200 },
      "downloads": {
        "client": { "sha1": "aaaaaaaaaaaaaaaa", "size": 10 },
        "server": { "sha1": "bbbbbbbbbbbbbbbb", "size": 20 },
        "client_mappings": { "sha1": "cccccccccccccccc", "size": 30 }
      },
      "logging": {
        "client": {
          "argument": "-Dlog4j.configurationFile=${path}",
          "file": {
            "id": "client-1.12.xml",
            "sha1": "dddddddddddddddd",
            "size": 40,
            "url": "https://example.invalid/a"
          }
        }
      },
      "libraries": [
        {
          "name": "org.lwjgl:lwjgl-freetype:3.3.3:natives-windows",
          "downloads": { "artifact": { "sha1": "e1e1e1e1e1e1e1e1" } },
          "rules": [{ "action": "allow", "os": { "name": "windows" } }]
        },
        {
          "name": "org.lwjgl:lwjgl-freetype:3.3.3:natives-linux",
          "downloads": { "artifact": { "sha1": "f1f1f1f1f1f1f1f1" } }
        },
        { "name": "com.example:removed:1.0" }
      ]
    }
    """;

    private const string OfficialJson = """
    {
      "id": "1.21.1",
      "mainClass": "net.minecraft.client.main.Main",
      "assetIndex": { "id": "17", "sha1": "2222222222222222", "size": 100, "totalSize": 200 },
      "downloads": {
        "client": { "sha1": "aaaaaaaaaaaaaaaa", "size": 10 },
        "server": { "sha1": "eeeeeeeeeeeeeeee", "size": 20 },
        "client_mappings": { "sha1": "9999999999999999", "size": 30 }
      },
      "logging": {
        "client": {
          "argument": "-Dlog4j2.formatMsgNoLookups=true -Dlog4j.configurationFile=${path}",
          "file": {
            "id": "client-1.12.xml",
            "sha1": "dddddddddddddddd",
            "size": 40,
            "url": "https://example.invalid/b"
          }
        }
      },
      "libraries": [
        {
          "name": "org.lwjgl:lwjgl-freetype:3.3.3:natives-windows",
          "downloads": { "artifact": { "sha1": "e2e2e2e2e2e2e2e2" } },
          "rules": [{ "action": "allow" }]
        },
        {
          "name": "org.lwjgl:lwjgl-freetype:3.4.3:natives-linux",
          "downloads": { "artifact": { "sha1": "f2f2f2f2f2f2f2f2" } }
        },
        { "name": "com.example:added:2.0" }
      ]
    }
    """;

    [TestMethod]
    public void Diff_DetectsAllSubFieldsOfSyncFields()
    {
        var local = JsonNode.Parse(LocalJson)!.AsObject();
        var official = JsonNode.Parse(OfficialJson)!.AsObject();

        var changes = VersionJsonSync.Diff(local, official);
        var text = string.Join("\n", changes);

        StringAssert.Contains(text, "assetIndex.sha1  11111111 → 22222222");
        StringAssert.Contains(text, "downloads.server.sha1  bbbbbbbb → eeeeeeee");
        StringAssert.Contains(text, "downloads.client_mappings.sha1  cccccccc → 99999999");
        StringAssert.Contains(text, "logging.client.argument");
        StringAssert.Contains(text, "logging.client.file.url  https://example.invalid/a → https://example.invalid/b");
        Assert.IsFalse(changes.Any(c => c.Contains("downloads.client.sha1")), "未变化的字段不应出现在差异里");
        Assert.IsFalse(changes.Any(c => c.Contains("assetIndex.id")), "未变化的字段不应出现在差异里");
    }

    [TestMethod]
    public void Diff_DetectsLibraryVersionChangeAndEntryContentChangePerClassifier()
    {
        var local = JsonNode.Parse(LocalJson)!.AsObject();
        var official = JsonNode.Parse(OfficialJson)!.AsObject();

        var changes = VersionJsonSync.Diff(local, official);

        Assert.IsTrue(
            changes.Any(c => c.StartsWith("libraries  org.lwjgl:lwjgl-freetype:natives-linux  3.3.3 → 3.4.3")),
            "库版本变化应按 classifier 区分并显示 旧 → 新");
        var entryChanged = changes.SingleOrDefault(c => c.Contains("natives-windows"));
        Assert.IsNotNull(entryChanged, "同版本但条目内容变化应单独标记");
        StringAssert.Contains(entryChanged, "(entry changed:");
        StringAssert.Contains(entryChanged, "downloads.artifact.sha1");
        StringAssert.Contains(entryChanged, "rules");
        Assert.IsTrue(changes.Contains("libraries  + com.example:added:2.0"));
        Assert.IsFalse(
            changes.Any(c => c.StartsWith("libraries  - ")),
            "官方清单之外的本地库条目（加载器库、个人库）应保留，不应报告为删除");
    }

    [TestMethod]
    public void BuildUpdated_SyncsOfficialLibrariesAndPreservesLoaderLibraries()
    {
        var local = JsonNode.Parse(LocalJson)!.AsObject();
        local["inheritsFrom"] = "parent";
        local["mainClass"] = "net.minecraftforge.bootstrap.ForgeBootstrap";
        var official = JsonNode.Parse(OfficialJson)!.AsObject();

        var updated = VersionJsonSync.BuildUpdated(local, official);

        var libraries = updated["libraries"]!.AsArray();
        var names = libraries.Select(lib => lib?["name"]?.ToString()).ToList();
        Assert.IsTrue(names.Contains("org.lwjgl:lwjgl-freetype:3.4.3:natives-linux"));
        Assert.IsTrue(names.Contains("com.example:added:2.0"), "本地缺少的官方库条目应追加");
        Assert.IsTrue(names.Contains("com.example:removed:1.0"), "本地额外库条目应保留");
        Assert.IsFalse(
            names.Contains("org.lwjgl:lwjgl-freetype:3.3.3:natives-linux"),
            "已有官方库条目应同步为官方内容");
        Assert.AreEqual("parent", updated["inheritsFrom"]!.GetValue<string>());
        Assert.AreEqual(
            "net.minecraftforge.bootstrap.ForgeBootstrap",
            updated["mainClass"]!.GetValue<string>());
        Assert.IsEmpty(VersionJsonSync.Diff(updated, official));
    }

    [TestMethod]
    public void ResolveVanillaName_UsesJsonContentInsteadOfCustomInstanceName()
    {
        const string instanceName = "26.3 Origin for MCARK";
        var root = Path.Combine(
            Path.GetTempPath(),
            "pcl-version-sync-" + Guid.NewGuid().ToString("N"));
        var instanceDir = Path.Combine(root, "versions", instanceName);
        Directory.CreateDirectory(instanceDir);
        try
        {
            var jsonPath = Path.Combine(instanceDir, instanceName + ".json");
            File.WriteAllText(
                jsonPath,
                """
                {
                  "id": "26.3 Origin for MCARK",
                  "type": "release",
                  "releaseTime": "2026-09-01T12:00:00+00:00",
                  "time": "2026-09-01T12:00:00+00:00",
                  "mainClass": "net.minecraft.client.main.Main",
                  "libraries": [{ "name": "com.example:vanilla-lib:1.0" }]
                }
                """);
            var instance = new McInstance(instanceDir);

            Assert.AreEqual("26.3", VersionJsonSync.ResolveVanillaName(instance));
            Assert.AreEqual(jsonPath, VersionJsonSync.ResolveLocalPath(instance));
        }
        finally
        {
            try
            {
                if (Directory.Exists(root))
                    Directory.Delete(root, true);
            }
            catch
            {
                // 清理失败不影响测试结论
            }
        }
    }

    [TestMethod]
    public void ResolveVanillaName_DetectsVersionFromLoaderLibraries()
    {
        const string instanceName = "我的世界";
        var root = Path.Combine(
            Path.GetTempPath(),
            "pcl-version-sync-" + Guid.NewGuid().ToString("N"));
        var instanceDir = Path.Combine(root, "versions", instanceName);
        Directory.CreateDirectory(instanceDir);
        try
        {
            File.WriteAllText(
                Path.Combine(instanceDir, instanceName + ".json"),
                """
                {
                  "id": "我的世界",
                  "type": "release",
                  "releaseTime": "2024-08-08T12:24:45+00:00",
                  "mainClass": "cpw.mods.bootstraplauncher.BootstrapLauncher",
                  "libraries": [
                    { "name": "net.minecraftforge:forge:1.20.1-47.2.0" }
                  ]
                }
                """);
            var instance = new McInstance(instanceDir);

            Assert.AreEqual("1.20.1", VersionJsonSync.ResolveVanillaName(instance));
        }
        finally
        {
            try
            {
                if (Directory.Exists(root))
                    Directory.Delete(root, true);
            }
            catch
            {
                // 清理失败不影响测试结论
            }
        }
    }

    [TestMethod]
    public void Diff_ReturnsEmptyForEquivalentJson()
    {
        var local = JsonNode.Parse(LocalJson)!.AsObject();
        var same = JsonNode.Parse(LocalJson)!.AsObject();

        Assert.IsEmpty(VersionJsonSync.Diff(local, same));
    }

    [TestMethod]
    public void DiffForRestore_CoversFieldsOutsideSyncScope()
    {
        var current = JsonNode.Parse("""
        {
          "id": "1.21.1",
          "mainClass": "old.Main",
          "arguments": { "game": ["--a"] },
          "downloads": { "client": { "sha1": "aaaa1111" } }
        }
        """)!.AsObject();
        var backup = JsonNode.Parse("""
        {
          "id": "1.21.1",
          "mainClass": "new.Main",
          "arguments": { "game": ["--a", "--b"] },
          "downloads": { "client": { "sha1": "bbbb2222" } }
        }
        """)!.AsObject();

        var changes = VersionJsonSync.DiffForRestore(current, backup);
        var text = string.Join("\n", changes);

        StringAssert.Contains(text, "mainClass  old.Main → new.Main");
        StringAssert.Contains(text, "downloads.client.sha1  aaaa1111 → bbbb2222");
        StringAssert.Contains(text, "arguments.game  (array 1 → 2)");
        Assert.IsFalse(text.Contains("id  "), "未变化的字段不应出现");
    }

    [TestMethod]
    public void Diff_HandlesDuplicateLibraryKeysLike1132()
    {
        const string duplicateLibraries = """
        {
          "id": "1.13.2",
          "libraries": [
            {
              "name": "org.lwjgl:lwjgl:3.1.6",
              "downloads": { "artifact": { "sha1": "aaaa1111", "size": 299086 } }
            },
            {
              "name": "org.lwjgl:lwjgl:3.1.6",
              "downloads": {
                "artifact": { "sha1": "aaaa1111", "size": 299086 },
                "classifiers": { "natives-windows": { "sha1": "bbbb2222", "size": 237025 } }
              },
              "natives": { "windows": "natives-windows" }
            }
          ]
        }
        """;

        var local = JsonNode.Parse(duplicateLibraries)!.AsObject();
        var same = JsonNode.Parse(duplicateLibraries)!.AsObject();
        Assert.IsEmpty(VersionJsonSync.Diff(local, same), "内容相同的重复库条目不应再产生虚假差异");

        var official = JsonNode.Parse(duplicateLibraries)!.AsObject();
        var officialLibraries = official["libraries"]!.AsArray();
        officialLibraries[1]!["downloads"]!["classifiers"]!["natives-windows"]!["sha1"] = "cccc3333";
        var changes = VersionJsonSync.Diff(local, official);
        Assert.HasCount(1, changes);
        StringAssert.Contains(changes[0], "org.lwjgl:lwjgl  3.1.6  (entry changed:");
        StringAssert.Contains(changes[0], "classifiers.natives-windows.sha1");

        var missingOne = JsonNode.Parse(duplicateLibraries)!.AsObject();
        missingOne["libraries"]!.AsArray().RemoveAt(1);
        var added = VersionJsonSync.Diff(missingOne, official);
        Assert.HasCount(1, added);
        Assert.AreEqual("libraries  + org.lwjgl:lwjgl:3.1.6", added[0]);
    }

    [TestMethod]
    public void DiffForRestore_CapsLongDiff()
    {
        var current = new JsonObject
        {
            ["libraries"] = new JsonArray(
                Enumerable.Range(0, 20)
                    .Select(i => (JsonNode)new JsonObject { ["name"] = $"com.example:lib{i}:1.0" })
                    .ToArray())
        };
        var backup = new JsonObject
        {
            ["libraries"] = new JsonArray(
                Enumerable.Range(0, 20)
                    .Select(i => (JsonNode)new JsonObject { ["name"] = $"com.example:lib{i}:2.0" })
                    .ToArray())
        };

        var changes = VersionJsonSync.DiffForRestore(current, backup);

        Assert.HasCount(13, changes);
        Assert.AreEqual("… (+8)", changes[^1]);
    }
}
