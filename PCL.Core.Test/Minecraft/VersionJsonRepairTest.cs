using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace PCL.Core.Test.Minecraft;

[TestClass]
public class VersionJsonRepairTest
{
    private const string VanillaJson = """
    {
      "id": "1.12.2",
      "type": "release",
      "releaseTime": "2017-09-18T08:39:46+00:00",
      "time": "2017-09-18T08:39:46+00:00",
      "assets": "1.12",
      "assetIndex": { "id": "1.12", "sha1": "aaaaaaaaaaaaaaaa", "size": 100, "totalSize": 200 },
      "downloads": { "client": { "sha1": "bbbbbbbbbbbbbbbb", "size": 10 } },
      "logging": { "client": { "argument": "-Dlog4j.configurationFile=${path}" } },
      "mainClass": "net.minecraft.client.main.Main",
      "libraries": [{ "name": "com.example:lib:1.0" }]
    }
    """;

    private const string MergedInstanceJson = """
    {
      "id": "1.12.2-OptiForge_Dev",
      "assets": "1.12",
      "mainClass": "net.minecraft.launchwrapper.Launch",
      "libraries": [
        { "name": "net.minecraftforge:forge:1.12.2-14.23.5.2864" }
      ]
    }
    """;

    private string _root = null!;
    private string _versionsDir = null!;

    [TestInitialize]
    public void Setup()
    {
        _root = Path.Combine(Path.GetTempPath(), "pcl-json-repair-" + Guid.NewGuid().ToString("N"));
        _versionsDir = Path.Combine(_root, "versions");
        Directory.CreateDirectory(_versionsDir);
    }

    [TestCleanup]
    public void Cleanup()
    {
        try
        {
            if (Directory.Exists(_root))
                Directory.Delete(_root, true);
        }
        catch
        {
            // 清理失败不影响测试结论
        }
    }

    [TestMethod]
    public void Inspect_HealthyJsonReturnsHealthy()
    {
        var (instance, path) = CreateInstance(
            "1.21.1",
            """
            {
              "id": "1.21.1",
              "type": "release",
              "releaseTime": "2024-08-08T12:24:45+00:00",
              "time": "2024-08-08T12:24:45+00:00",
              "mainClass": "net.minecraft.client.main.Main",
              "libraries": []
            }
            """);

        var result = VersionJsonRepair.Inspect(instance);

        Assert.AreEqual(VersionJsonRepairState.Healthy, result.State);
        Assert.IsEmpty(result.Changes);
        Assert.IsNull(result.RepairedJson);
        Assert.IsTrue(File.Exists(path));
    }

    [TestMethod]
    public void Inspect_MergedInstanceFillsMissingFieldsFromVanilla()
    {
        WriteVanilla("1.12.2", VanillaJson);
        var (instance, _) = CreateInstance("1.12.2-OptiForge_Dev", MergedInstanceJson);

        var result = VersionJsonRepair.Inspect(instance);

        Assert.AreEqual(VersionJsonRepairState.Repairable, result.State);
        var repaired = result.RepairedJson;
        Assert.IsNotNull(repaired);
        Assert.AreEqual("release", repaired["type"]!.ToString());
        Assert.AreEqual("2017-09-18T08:39:46+00:00", repaired["releaseTime"]!.ToString());
        Assert.AreEqual("2017-09-18T08:39:46+00:00", repaired["time"]!.ToString());
        Assert.IsNotNull(repaired["assetIndex"]);
        Assert.IsNotNull(repaired["downloads"]);
        Assert.IsNotNull(repaired["logging"]);
        Assert.AreEqual("1.12", repaired["assets"]!.ToString(), "assets 字段不应被改动");
        Assert.AreEqual("net.minecraft.launchwrapper.Launch", repaired["mainClass"]!.ToString());
        Assert.IsTrue(
            repaired["libraries"]!.AsArray().Any(lib =>
                lib?["name"]?.ToString() == "net.minecraftforge:forge:1.12.2-14.23.5.2864"),
            "不应替换加载器库条目");
        Assert.HasCount(6, result.Changes);
    }

    [TestMethod]
    public void Inspect_DoesNotOverwriteExistingFields()
    {
        WriteVanilla("1.12.2", VanillaJson);
        var (instance, _) = CreateInstance(
            "1.12.2-OptiForge_Dev",
            """
            {
              "id": "1.12.2-OptiForge_Dev",
              "type": "custom",
              "releaseTime": "2020-01-01T00:00:00+00:00",
              "time": "2020-01-02T00:00:00+00:00",
              "assets": "custom-assets",
              "assetIndex": { "id": "custom", "sha1": "cccccccccccccccc", "size": 1, "totalSize": 2 },
              "downloads": { "client": { "sha1": "dddddddddddddddd", "size": 1 } },
              "logging": { "client": { "argument": "-Dcustom=true" } },
              "mainClass": "net.minecraft.launchwrapper.Launch",
              "libraries": [{ "name": "net.minecraftforge:forge:1.12.2-14.23.5.2864" }]
            }
            """);

        var result = VersionJsonRepair.Inspect(instance);

        Assert.AreEqual(VersionJsonRepairState.Healthy, result.State);
        Assert.IsEmpty(result.Changes);
    }

    [TestMethod]
    public void Inspect_RemovesSelfReferencingInheritsFrom()
    {
        var (instance, _) = CreateInstance(
            "1.12.2-OptiForge_Dev",
            """
            {
              "id": "1.12.2-OptiForge_Dev",
              "inheritsFrom": "1.12.2-OptiForge_Dev",
              "type": "release",
              "releaseTime": "2017-09-18T08:39:46+00:00",
              "time": "2017-09-18T08:39:46+00:00",
              "mainClass": "net.minecraft.launchwrapper.Launch",
              "libraries": []
            }
            """);

        var result = VersionJsonRepair.Inspect(instance);

        Assert.AreEqual(VersionJsonRepairState.Repairable, result.State);
        Assert.IsFalse(result.RepairedJson!.ContainsKey("inheritsFrom"));
    }

    [TestMethod]
    public void Inspect_FillsMissingId()
    {
        var (instance, _) = CreateInstance(
            "1.21.1",
            """
            {
              "type": "release",
              "releaseTime": "2024-08-08T12:24:45+00:00",
              "time": "2024-08-08T12:24:45+00:00",
              "mainClass": "net.minecraft.client.main.Main",
              "libraries": []
            }
            """);

        var result = VersionJsonRepair.Inspect(instance);

        Assert.AreEqual(VersionJsonRepairState.Repairable, result.State);
        Assert.AreEqual("1.21.1", result.RepairedJson!["id"]!.ToString());
    }

    [TestMethod]
    public void Inspect_SyntaxBrokenRestoresLatestValidBackup()
    {
        var (instance, path) = CreateInstance("1.21.1", MergedInstanceJson.Replace("1.12.2-OptiForge_Dev", "1.21.1"));
        var backup = VersionFileBackupStore.Create(path, VersionFileBackupKind.Sync);
        Assert.IsNotNull(backup);
        const string broken = """{ "id": "1.21.1", "mainClass": "oops" """;
        File.WriteAllText(path, broken, new UTF8Encoding(false));

        var result = VersionJsonRepair.Inspect(instance);

        Assert.AreEqual(VersionJsonRepairState.Repairable, result.State);
        Assert.IsNotNull(result.RepairedJson);
        Assert.AreEqual("1.21.1", result.RepairedJson["id"]!.ToString());

        var error = VersionJsonRepair.Apply(result);
        Assert.IsNull(error);
        var repaired = JsonNode.Parse(File.ReadAllText(path))!.AsObject();
        Assert.AreEqual("1.21.1", repaired["id"]!.ToString());
        var backups = VersionFileBackupStore.List(path);
        Assert.IsTrue(backups.Any(b => b.Kind == VersionFileBackupKind.Repair));
        Assert.AreEqual(
            broken,
            File.ReadAllText(backups.Single(b => b.Kind == VersionFileBackupKind.Repair).Path));
    }

    [TestMethod]
    public void Inspect_SyntaxBrokenWithoutBackupIsUnrepairable()
    {
        var (instance, _) = CreateInstance("1.21.1", "{ not json");

        var result = VersionJsonRepair.Inspect(instance);

        Assert.AreEqual(VersionJsonRepairState.Unrepairable, result.State);
        Assert.IsFalse(string.IsNullOrWhiteSpace(result.Reason));
        Assert.IsNotNull(VersionJsonRepair.Apply(result), "不可修复时不应写入");
    }

    [TestMethod]
    public void Inspect_MissingMainClassIsUnrepairable()
    {
        var (instance, _) = CreateInstance(
            "1.21.1",
            """
            {
              "id": "1.21.1",
              "type": "release",
              "releaseTime": "2024-08-08T12:24:45+00:00",
              "time": "2024-08-08T12:24:45+00:00",
              "libraries": []
            }
            """);

        var result = VersionJsonRepair.Inspect(instance);

        Assert.AreEqual(VersionJsonRepairState.Unrepairable, result.State);
        Assert.IsFalse(string.IsNullOrWhiteSpace(result.Reason));
    }

    [TestMethod]
    public void Inspect_HmclPatchesFormatIsNotConverted()
    {
        var (instance, _) = CreateInstance(
            "hmcl-instance",
            """
            {
              "id": "hmcl-instance",
              "patches": [
                { "id": "game", "version": "1.12.2" },
                { "id": "forge", "version": "14.23.5.2864" }
              ],
              "libraries": []
            }
            """);

        var result = VersionJsonRepair.Inspect(instance);

        Assert.AreEqual(VersionJsonRepairState.Healthy, result.State);
        Assert.IsNull(result.RepairedJson);
    }

    [TestMethod]
    public void Inspect_InheritsFromMissingParentOnlyWarns()
    {
        var (instance, _) = CreateInstance(
            "1.12.2-forge",
            """
            {
              "id": "1.12.2-forge",
              "inheritsFrom": "1.12.2",
              "mainClass": "net.minecraft.launchwrapper.Launch",
              "libraries": []
            }
            """);

        var result = VersionJsonRepair.Inspect(instance);

        Assert.AreEqual(VersionJsonRepairState.Healthy, result.State);
        Assert.HasCount(1, result.Warnings);
    }

    [TestMethod]
    public void Apply_WritesRepairedJsonAndCreatesRepairBackup()
    {
        WriteVanilla("1.12.2", VanillaJson);
        var (instance, path) = CreateInstance("1.12.2-OptiForge_Dev", MergedInstanceJson);
        var original = File.ReadAllText(path);

        var result = VersionJsonRepair.Inspect(instance);
        Assert.AreEqual(VersionJsonRepairState.Repairable, result.State);

        var error = VersionJsonRepair.Apply(result);

        Assert.IsNull(error);
        var repaired = JsonNode.Parse(File.ReadAllText(path))!.AsObject();
        Assert.AreEqual("release", repaired["type"]!.ToString());
        Assert.IsNotNull(repaired["assetIndex"]);
        var backups = VersionFileBackupStore.List(path);
        var repairBackup = backups.Single(b => b.Kind == VersionFileBackupKind.Repair);
        Assert.AreEqual(original, File.ReadAllText(repairBackup.Path));
        Assert.IsFalse(File.Exists(path + ".tmp"));
    }

    [TestMethod]
    public void Inspect_RemovesSelfReferenceByJsonIdWhenFolderRenamed()
    {
        var (instance, _) = CreateInstance(
            "renamed-folder",
            """
            {
              "id": "1.12.2-forge",
              "inheritsFrom": "1.12.2-forge",
              "type": "release",
              "releaseTime": "2017-09-18T08:39:46+00:00",
              "time": "2017-09-18T08:39:46+00:00",
              "mainClass": "net.minecraft.launchwrapper.Launch",
              "libraries": []
            }
            """);

        var result = VersionJsonRepair.Inspect(instance);

        Assert.AreEqual(VersionJsonRepairState.Repairable, result.State);
        Assert.IsFalse(result.RepairedJson!.ContainsKey("inheritsFrom"));
    }

    [TestMethod]
    public void Inspect_NonVanillaCandidateIsRejected()
    {
        // 候选版本文件本身是加载器实例（带 inheritsFrom），不应从中复制原版字段
        WriteVanilla(
            "1.12.2",
            """
            {
              "id": "1.12.2",
              "inheritsFrom": "1.20.1",
              "releaseTime": "2099-01-01T00:00:00+00:00",
              "time": "2099-01-01T00:00:00+00:00",
              "type": "custom",
              "assetIndex": { "id": "fake" },
              "downloads": {},
              "logging": {},
              "mainClass": "net.minecraft.client.main.Main",
              "libraries": []
            }
            """);
        var (instance, path) = CreateInstance("1.12.2-OptiForge_Dev", MergedInstanceJson);
        var original = File.ReadAllText(path);

        var result = VersionJsonRepair.Inspect(instance);

        Assert.AreEqual(VersionJsonRepairState.Healthy, result.State);
        Assert.IsNull(result.RepairedJson);
        Assert.IsTrue(result.Warnings.Count > 0, "应提示缺少字段且找不到原版版本文件");
        Assert.AreEqual(original, File.ReadAllText(path));
    }

    [TestMethod]
    public void Inspect_ReadFailureIsUnrepairableAndDoesNotOverwrite()
    {
        var (instance, path) = CreateInstance("1.21.1", MergedInstanceJson.Replace("1.12.2-OptiForge_Dev", "1.21.1"));
        VersionFileBackupStore.Create(path, VersionFileBackupKind.Sync);
        var original = File.ReadAllText(path);

        VersionJsonRepairResult result;
        using (File.Open(path, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            result = VersionJsonRepair.Inspect(instance);
        }

        Assert.AreEqual(VersionJsonRepairState.Unrepairable, result.State);
        Assert.IsFalse(string.IsNullOrWhiteSpace(result.Reason));
        Assert.IsNotNull(VersionJsonRepair.Apply(result), "不可修复时不应写入");
        Assert.AreEqual(original, File.ReadAllText(path));
        Assert.IsFalse(VersionFileBackupStore.List(path).Any(b => b.Kind == VersionFileBackupKind.Repair));
    }

    private void WriteVanilla(string versionName, string json)
    {
        var directory = Path.Combine(_versionsDir, versionName);
        Directory.CreateDirectory(directory);
        File.WriteAllText(
            Path.Combine(directory, versionName + ".json"),
            json,
            new UTF8Encoding(false));
    }

    private (McInstance Instance, string JsonPath) CreateInstance(string name, string json)
    {
        var directory = Path.Combine(_versionsDir, name);
        Directory.CreateDirectory(directory);
        var path = Path.Combine(directory, name + ".json");
        File.WriteAllText(path, json, new UTF8Encoding(false));
        return (new McInstance(directory), path);
    }
}
