using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace PCL.Core.Test.App;

/// <summary>
/// 版本号与元数据一致性门禁（M-04）：metadata.json 必须可解析且与 PCL.Launcher.csproj 的版本字段一致，
/// 四个完整语言包不得缺少基准语言（zh-CN）的键。CI 的 dotnet test 失败即拦截。
/// </summary>
[TestClass]
public class MetadataConsistencyTest
{
    private static readonly string[] CompleteLanguages = ["zh-CN", "zh-TW", "en-US", "en-GB"];

    [TestMethod]
    public void MetadataJsonShouldBeValidAndContainExpectedFields()
    {
        var metadata = LoadMetadataJson();
        Assert.IsFalse(
            string.IsNullOrWhiteSpace(metadata["name"]?.ToString()),
            "metadata.json 缺少 name");

        var version = metadata["version"] as JsonObject;
        Assert.IsNotNull(version, "metadata.json 缺少 version 对象");

        var baseVersion = version["base"]?.ToString();
        Assert.IsFalse(string.IsNullOrWhiteSpace(baseVersion), "metadata.json 缺少 version.base");
        Assert.IsTrue(
            Regex.IsMatch(baseVersion!, @"^\d+\.\d+\.\d+$"),
            $"metadata.json 的 version.base 不符合 X.Y.Z 格式：{baseVersion}");

        var codeNode = version["code"];
        Assert.IsNotNull(codeNode, "metadata.json 缺少 version.code");
        Assert.IsTrue(
            int.TryParse(codeNode!.ToString(), out var code) && code > 0,
            $"metadata.json 的 version.code 必须是正整数：{codeNode}");

        Assert.IsFalse(
            string.IsNullOrWhiteSpace(version["upstream"]?.ToString()),
            "metadata.json 缺少 version.upstream");
        Assert.IsNotNull(metadata["licenses"] as JsonArray, "metadata.json 缺少 licenses 数组");
    }

    [TestMethod]
    public void LauncherCsprojVersionsShouldMatchMetadata()
    {
        var metadata = LoadMetadataJson();
        var baseVersion = metadata["version"]?["base"]?.ToString();

        var csprojPath = Path.Combine(GetRepositoryRoot(), "PCL.Launcher", "PCL.Launcher.csproj");
        Assert.IsTrue(File.Exists(csprojPath), $"缺少 PCL.Launcher.csproj：{csprojPath}");
        var project = XDocument.Load(csprojPath).Root;
        Assert.IsNotNull(project);
        Assert.AreEqual("Project", project.Name.LocalName);

        foreach (var field in new[] { "Version", "AssemblyVersion", "FileVersion", "InformationalVersion" })
        {
            var value = project
                .Descendants()
                .FirstOrDefault(element => element.Name.LocalName == field)
                ?.Value.Trim();
            Assert.IsFalse(
                string.IsNullOrWhiteSpace(value),
                $"PCL.Launcher.csproj 缺少 <{field}>");
            Assert.AreEqual(
                baseVersion,
                value,
                $"PCL.Launcher.csproj 的 <{field}>（{value}）与 metadata.json 的 version.base（{baseVersion}）不一致");
        }
    }

    [TestMethod]
    public void CompleteLanguagePacksShouldContainAllBaseKeys()
    {
        var root = GetRepositoryRoot();
        var languagesDirectory = Path.Combine(root, "PCL.Localization", "Languages");
        var baseKeys = LoadLanguageKeys(Path.Combine(languagesDirectory, "zh-CN.axaml"));
        Assert.IsTrue(baseKeys.Count > 0, "zh-CN.axaml 不含任何语言键");

        foreach (var language in CompleteLanguages)
        {
            var path = Path.Combine(languagesDirectory, $"{language}.axaml");
            Assert.IsTrue(File.Exists(path), $"缺少语言文件：{language}.axaml");
            var keys = LoadLanguageKeys(path);
            var missing = baseKeys
                .Except(keys)
                .OrderBy(key => key, StringComparer.Ordinal)
                .ToArray();
            Assert.IsEmpty(
                missing,
                $"{language}.axaml 缺少 zh-CN 中的语言键：{string.Join(", ", missing)}");
        }
    }

    private static JsonObject LoadMetadataJson()
    {
        var path = Path.Combine(
            GetRepositoryRoot(),
            "PCL.Launcher",
            "Resources",
            "metadata.json");
        Assert.IsTrue(File.Exists(path), $"缺少 metadata.json：{path}");
        try
        {
            var text = File.ReadAllText(path);
            var node = JsonNode.Parse(text) as JsonObject;
            Assert.IsNotNull(node, "metadata.json 顶层必须是 JSON 对象");
            return node;
        }
        catch (Exception ex) when (ex is not AssertFailedException)
        {
            Assert.Fail($"metadata.json 不是合法 JSON：{ex.Message}");
            return null!;
        }
    }

    private static HashSet<string> LoadLanguageKeys(string path)
    {
        var document = XDocument.Load(path);
        var keyAttributeName = XName.Get("Key", "http://schemas.microsoft.com/winfx/2006/xaml");
        return document
            .Descendants()
            .Select(element => element.Attribute(keyAttributeName)?.Value)
            .Where(key => !string.IsNullOrWhiteSpace(key))
            .Select(key => key!)
            .ToHashSet(StringComparer.Ordinal);
    }

    private static string GetRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (Directory.Exists(Path.Combine(directory.FullName, "PCL.Core")))
                return directory.FullName;
            directory = directory.Parent;
        }

        Assert.Fail("无法定位仓库根目录");
        return string.Empty;
    }
}
