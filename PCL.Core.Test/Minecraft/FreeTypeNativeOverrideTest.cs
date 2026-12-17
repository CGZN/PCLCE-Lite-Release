using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using PCL.Core.Platform;
using PCL.Platform;

namespace PCL.Core.Test.Minecraft;

/// <summary>
/// 覆盖表对 lwjgl-freetype 的映射约束：3.4.3 / 3.4.1 整组替换，3.3.3 只替换原生库 classifier；
/// 未列入精确表的任意 3.3.x / 3.4.x 与旧 3.4.3-mojang 由动态判定收敛到 2.15.0 构建。
/// </summary>
[TestClass]
[DoNotParallelize]
public class FreeTypeNativeOverrideTest
{
    private static readonly string[] FreeType333Classifiers =
    [
        "natives-windows",
        "natives-windows-arm64",
        "natives-windows-x86",
        "natives-linux",
        "natives-macos-patch",
        "natives-macos-arm64"
    ];

    [TestMethod]
    public void OverrideTableShouldPatchOnlyNativeClassifiersFor333()
    {
        var replacements = LoadReplacements();
        Assert.IsFalse(
            replacements.ContainsKey("org.lwjgl:lwjgl-freetype:3.3.3"),
            "3.3.3 核心 Java 库不得替换：3.4.x 绑定依赖 lwjgl core 3.4.x 的 API");

        foreach (var classifier in FreeType333Classifiers)
        {
            var key = $"org.lwjgl:lwjgl-freetype:3.3.3:{classifier}";
            Assert.IsTrue(replacements.ContainsKey(key), $"覆盖表缺少 {key}");
            var entry = replacements[key]!.AsObject();
            var name = entry["name"]?.ToString() ?? "";
            Assert.IsTrue(
                name.StartsWith("org.lwjgl:lwjgl-freetype:", StringComparison.Ordinal)
                && name.Contains("-mojang-", StringComparison.Ordinal),
                $"{key} 的目标必须是 Mojang 修补版：{name}");

            var expectedClassifier = classifier == "natives-macos-patch"
                ? "natives-macos"
                : classifier;
            Assert.IsTrue(
                name.EndsWith($":{expectedClassifier}", StringComparison.Ordinal),
                $"{key} 的目标 classifier 应为 {expectedClassifier}：{name}");

            var sha1 = entry["sha1"]?.ToString() ?? "";
            Assert.AreEqual(40, sha1.Length, $"{key} 的 sha1 长度应为 40");
            Assert.IsTrue(sha1.All(Uri.IsHexDigit), $"{key} 的 sha1 不是十六进制：{sha1}");
            Assert.IsTrue(
                long.TryParse(entry["size"]?.ToString(), out var size) && size > 0,
                $"{key} 缺少有效的 size");
        }
    }

    [TestMethod]
    public void OverrideTableShouldPatch343And341AsConsistentSets()
    {
        var replacements = LoadReplacements();
        var expectedClassifiers = new Dictionary<string, string[]>
        {
            ["3.4.3"] =
            [
                "natives-windows",
                "natives-windows-arm64",
                "natives-linux",
                "natives-macos",
                "natives-macos-arm64"
            ],
            ["3.4.1"] =
            [
                "natives-windows",
                "natives-windows-arm64",
                "natives-windows-x86",
                "natives-linux",
                "natives-macos",
                "natives-macos-arm64"
            ]
        };

        foreach (var (version, classifiers) in expectedClassifiers)
        {
            var coreKey = $"org.lwjgl:lwjgl-freetype:{version}";
            Assert.IsTrue(replacements.ContainsKey(coreKey), $"覆盖表缺少核心库映射 {coreKey}");
            var coreName = replacements[coreKey]!["name"]!.ToString();
            StringAssert.StartsWith(coreName, $"org.lwjgl:lwjgl-freetype:{version}-mojang-");
            Assert.AreEqual(3, coreName.Split(':').Length, $"{coreKey} 目标应为无 classifier 的核心库");
            AssertValidArtifact(coreKey, replacements[coreKey]!.AsObject());

            foreach (var classifier in classifiers)
            {
                var key = $"{coreKey}:{classifier}";
                Assert.IsTrue(replacements.ContainsKey(key), $"覆盖表缺少原生库映射 {key}");
                var entry = replacements[key]!.AsObject();
                var name = entry["name"]?.ToString() ?? "";
                StringAssert.StartsWith(name, $"org.lwjgl:lwjgl-freetype:{version}-mojang-");
                Assert.IsTrue(
                    name.EndsWith($":{classifier}", StringComparison.Ordinal),
                    $"{key} 应保持同一 classifier：{name}");
                AssertValidArtifact(key, entry);
            }
        }

        // 3.4.3 没有 x86 修补版，x86 只能回落到 3.4.1;3.3.3 的 x86 原生库映射也指向 3.4.1
        Assert.IsFalse(
            replacements.ContainsKey("org.lwjgl:lwjgl-freetype:3.4.3:natives-windows-x86"));
        StringAssert.StartsWith(
            replacements["org.lwjgl:lwjgl-freetype:3.3.3:natives-windows-x86"]!["name"]!.ToString(),
            "org.lwjgl:lwjgl-freetype:3.4.1-mojang-");
    }

    [TestMethod]
    public void LibraryListShouldApplyOverrideTableFromEmbeddedResource()
    {
        var replacements = LoadReplacements();
        var tempRoot = Path.Combine(Path.GetTempPath(), "pcl-override-test-" + Guid.NewGuid().ToString("N"));
        ApplicationRuntime.ResetForTests();
        try
        {
            var provider = new TestServiceProvider().Add<IResourceStore>(new LauncherResourceStore());
            ApplicationRuntime.Initialize(new ApplicationServices
            {
                Platform = new PlatformModule(),
                Ui = new UiModule(),
                Services = provider
            });

            // 3.4.3：核心库与原生库都应整组替换为 -mojang- 修补版
            var json343 = JsonNode.Parse("""
            {
              "libraries": [
                {
                  "name": "org.lwjgl:lwjgl-freetype:3.4.3",
                  "downloads": {
                    "artifact": {
                      "path": "org/lwjgl/lwjgl-freetype/3.4.3/lwjgl-freetype-3.4.3.jar",
                      "url": "https://libraries.minecraft.net/org/lwjgl/lwjgl-freetype/3.4.3/lwjgl-freetype-3.4.3.jar",
                      "sha1": "old-core",
                      "size": 1
                    }
                  }
                },
                {
                  "name": "org.lwjgl:lwjgl-freetype:3.4.3:natives-windows",
                  "downloads": {
                    "artifact": {
                      "path": "org/lwjgl/lwjgl-freetype/3.4.3/lwjgl-freetype-3.4.3-natives-windows.jar",
                      "url": "https://libraries.minecraft.net/org/lwjgl/lwjgl-freetype/3.4.3/lwjgl-freetype-3.4.3-natives-windows.jar",
                      "sha1": "old-native",
                      "size": 1
                    }
                  }
                }
              ]
            }
            """)!.AsObject();

            var tokens343 = Libraries.McLibListGetWithJson(json343, customMcFolder: tempRoot);
            Assert.HasCount(2, tokens343);
            AssertOverrideApplied(
                tokens343,
                "org.lwjgl:lwjgl-freetype:3.4.3-mojang-2.15.0",
                replacements["org.lwjgl:lwjgl-freetype:3.4.3"]!.AsObject());
            AssertOverrideApplied(
                tokens343,
                "org.lwjgl:lwjgl-freetype:3.4.3-mojang-2.15.0:natives-windows",
                replacements["org.lwjgl:lwjgl-freetype:3.4.3:natives-windows"]!.AsObject());

            // 3.3.3：核心 Java 库保持 3.3.3，原生库替换为 3.4.x 修补版（x86 回落 3.4.1）
            var json333 = JsonNode.Parse("""
            {
              "libraries": [
                {
                  "name": "org.lwjgl:lwjgl-freetype:3.3.3",
                  "downloads": {
                    "artifact": {
                      "path": "org/lwjgl/lwjgl-freetype/3.3.3/lwjgl-freetype-3.3.3.jar",
                      "url": "https://libraries.minecraft.net/org/lwjgl/lwjgl-freetype/3.3.3/lwjgl-freetype-3.3.3.jar",
                      "sha1": "keep-core",
                      "size": 2
                    }
                  }
                },
                {
                  "name": "org.lwjgl:lwjgl-freetype:3.3.3:natives-windows",
                  "downloads": {
                    "artifact": {
                      "path": "org/lwjgl/lwjgl-freetype/3.3.3/lwjgl-freetype-3.3.3-natives-windows.jar",
                      "url": "https://libraries.minecraft.net/org/lwjgl/lwjgl-freetype/3.3.3/lwjgl-freetype-3.3.3-natives-windows.jar",
                      "sha1": "old-native-333",
                      "size": 1
                    }
                  }
                },
                {
                  "name": "org.lwjgl:lwjgl-freetype:3.3.3:natives-windows-x86",
                  "downloads": {
                    "artifact": {
                      "path": "org/lwjgl/lwjgl-freetype/3.3.3/lwjgl-freetype-3.3.3-natives-windows-x86.jar",
                      "url": "https://libraries.minecraft.net/org/lwjgl/lwjgl-freetype/3.3.3/lwjgl-freetype-3.3.3-natives-windows-x86.jar",
                      "sha1": "old-native-x86",
                      "size": 1
                    }
                  }
                }
              ]
            }
            """)!.AsObject();

            var tokens333 = Libraries.McLibListGetWithJson(json333, customMcFolder: tempRoot);
            Assert.HasCount(3, tokens333);
            var core = tokens333.Single(t => t.OriginalName == "org.lwjgl:lwjgl-freetype:3.3.3");
            Assert.AreEqual("keep-core", core.Sha1, "3.3.3 核心 Java 库不得被替换");
            Assert.AreEqual(2L, core.size);
            AssertOverrideApplied(
                tokens333,
                "org.lwjgl:lwjgl-freetype:3.4.3-mojang-2.15.0:natives-windows",
                replacements["org.lwjgl:lwjgl-freetype:3.3.3:natives-windows"]!.AsObject());
            AssertOverrideApplied(
                tokens333,
                "org.lwjgl:lwjgl-freetype:3.4.1-mojang-2.15.0.3:natives-windows-x86",
                replacements["org.lwjgl:lwjgl-freetype:3.3.3:natives-windows-x86"]!.AsObject());
        }
        finally
        {
            ApplicationRuntime.Shutdown();
            ApplicationRuntime.ResetForTests();
            try
            {
                if (Directory.Exists(tempRoot))
                    Directory.Delete(tempRoot, true);
            }
            catch
            {
                // 临时目录清理失败不影响测试结论
            }
        }
    }

    [TestMethod]
    public void PatchedLibraryVersionShouldDetectNativeOnlyReplacement()
    {
        var unpatched = new[]
        {
            Token("org.lwjgl:lwjgl-freetype:3.3.3"),
            Token("org.lwjgl:lwjgl-freetype:3.3.3:natives-windows")
        };
        Assert.AreEqual(
            "3.3.3",
            SecurityDetection.GetLibraryVersion(unpatched, "org.lwjgl", "lwjgl-freetype"));
        Assert.IsNull(
            SecurityDetection.GetPatchedLibraryVersion(unpatched, "org.lwjgl", "lwjgl-freetype"));

        var nativePatched = new[]
        {
            Token("org.lwjgl:lwjgl-freetype:3.3.3"),
            Token("org.lwjgl:lwjgl-freetype:3.4.3-mojang-2.15.0:natives-windows"),
            Token("org.lwjgl:lwjgl-freetype:3.4.1-mojang-2.15.0.3:natives-windows-x86")
        };
        Assert.AreEqual(
            "3.3.3",
            SecurityDetection.GetLibraryVersion(nativePatched, "org.lwjgl", "lwjgl-freetype"));
        Assert.AreEqual(
            "3.4.3-mojang-2.15.0",
            SecurityDetection.GetPatchedLibraryVersion(nativePatched, "org.lwjgl", "lwjgl-freetype"));

        var fullPatched = new[] { Token("org.lwjgl:lwjgl-freetype:3.4.3-mojang-2.15.0") };
        Assert.AreEqual(
            "3.4.3-mojang-2.15.0",
            SecurityDetection.GetLibraryVersion(fullPatched, "org.lwjgl", "lwjgl-freetype"));
        Assert.AreEqual(
            "3.4.3-mojang-2.15.0",
            SecurityDetection.GetPatchedLibraryVersion(fullPatched, "org.lwjgl", "lwjgl-freetype"));

        var unrelated = new[] { Token("org.apache.logging.log4j:log4j-core:2.8.1") };
        Assert.IsNull(SecurityDetection.GetLibraryVersion(unrelated, "org.lwjgl", "lwjgl-freetype"));
        Assert.IsNull(SecurityDetection.GetPatchedLibraryVersion(unrelated, "org.lwjgl", "lwjgl-freetype"));
    }

    [TestMethod]
    public void DynamicVersionDetectionShouldCoverArbitraryVersionsAndOldMojangBuilds()
    {
        var replacements = LoadReplacements();
        var tempRoot = Path.Combine(Path.GetTempPath(), "pcl-override-dynamic-test-" + Guid.NewGuid().ToString("N"));
        ApplicationRuntime.ResetForTests();
        try
        {
            var provider = new TestServiceProvider()
                .Add<IResourceStore>(new LauncherResourceStore())
                .Add<IMinecraftPlatformRules>(new WindowsMinecraftPlatformRules());
            ApplicationRuntime.Initialize(new ApplicationServices
            {
                Platform = new PlatformModule(),
                Ui = new UiModule(),
                Services = provider
            });

            // 任意 3.4.x：核心 Java 绑定保持原版本，原生库收敛到 3.4.3-mojang-2.15.0，x86 回退 3.4.1
            var tokens342 = Libraries.McLibListGetWithJson(JsonNode.Parse("""
            {
              "libraries": [
                { "name": "org.lwjgl:lwjgl-freetype:3.4.2" },
                { "name": "org.lwjgl:lwjgl-freetype:3.4.2:natives-windows" },
                { "name": "org.lwjgl:lwjgl-freetype:3.4.2:natives-windows-x86" },
                { "name": "org.lwjgl:lwjgl-freetype:3.4.2:natives-macos-patch" }
              ]
            }
            """)!.AsObject(), customMcFolder: tempRoot);
            Assert.HasCount(4, tokens342);
            Assert.IsTrue(tokens342.Any(t => t.OriginalName == "org.lwjgl:lwjgl-freetype:3.4.2"),
                "3.4.2 核心 Java 库不得被替换");
            AssertOverrideApplied(
                tokens342,
                "org.lwjgl:lwjgl-freetype:3.4.3-mojang-2.15.0:natives-windows",
                replacements["org.lwjgl:lwjgl-freetype:3.4.3:natives-windows"]!.AsObject());
            AssertOverrideApplied(
                tokens342,
                "org.lwjgl:lwjgl-freetype:3.4.1-mojang-2.15.0.3:natives-windows-x86",
                replacements["org.lwjgl:lwjgl-freetype:3.4.1:natives-windows-x86"]!.AsObject());
            AssertOverrideApplied(
                tokens342,
                "org.lwjgl:lwjgl-freetype:3.4.3-mojang-2.15.0:natives-macos",
                replacements["org.lwjgl:lwjgl-freetype:3.4.3:natives-macos"]!.AsObject());

            // 任意 3.3.x：核心保持 3.3.2，原生库同样收敛到 3.4.3-mojang-2.15.0（x86 回退 3.4.1）
            var tokens332 = Libraries.McLibListGetWithJson(JsonNode.Parse("""
            {
              "libraries": [
                { "name": "org.lwjgl:lwjgl-freetype:3.3.2" },
                { "name": "org.lwjgl:lwjgl-freetype:3.3.2:natives-windows" },
                { "name": "org.lwjgl:lwjgl-freetype:3.3.2:natives-windows-x86" }
              ]
            }
            """)!.AsObject(), customMcFolder: tempRoot);
            Assert.HasCount(3, tokens332);
            Assert.IsTrue(tokens332.Any(t => t.OriginalName == "org.lwjgl:lwjgl-freetype:3.3.2"),
                "3.3.2 核心 Java 库不得被替换");
            AssertOverrideApplied(
                tokens332,
                "org.lwjgl:lwjgl-freetype:3.4.3-mojang-2.15.0:natives-windows",
                replacements["org.lwjgl:lwjgl-freetype:3.4.3:natives-windows"]!.AsObject());
            AssertOverrideApplied(
                tokens332,
                "org.lwjgl:lwjgl-freetype:3.4.1-mojang-2.15.0.3:natives-windows-x86",
                replacements["org.lwjgl:lwjgl-freetype:3.4.1:natives-windows-x86"]!.AsObject());

            // 旧 3.4.3-mojang（不含 2.15.0）：核心与原生库都升级到 3.4.3-mojang-2.15.0
            var tokensOldMojang = Libraries.McLibListGetWithJson(JsonNode.Parse("""
            {
              "libraries": [
                { "name": "org.lwjgl:lwjgl-freetype:3.4.3-mojang" },
                { "name": "org.lwjgl:lwjgl-freetype:3.4.3-mojang:natives-windows" }
              ]
            }
            """)!.AsObject(), customMcFolder: tempRoot);
            Assert.HasCount(2, tokensOldMojang);
            AssertOverrideApplied(
                tokensOldMojang,
                "org.lwjgl:lwjgl-freetype:3.4.3-mojang-2.15.0",
                replacements["org.lwjgl:lwjgl-freetype:3.4.3"]!.AsObject());
            AssertOverrideApplied(
                tokensOldMojang,
                "org.lwjgl:lwjgl-freetype:3.4.3-mojang-2.15.0:natives-windows",
                replacements["org.lwjgl:lwjgl-freetype:3.4.3:natives-windows"]!.AsObject());

            // 旧 3.4.1-mojang：同版本升级到 3.4.1-mojang-2.15.0.3
            var tokensOldMojang341 = Libraries.McLibListGetWithJson(JsonNode.Parse("""
            {
              "libraries": [
                { "name": "org.lwjgl:lwjgl-freetype:3.4.1-mojang" },
                { "name": "org.lwjgl:lwjgl-freetype:3.4.1-mojang:natives-windows" }
              ]
            }
            """)!.AsObject(), customMcFolder: tempRoot);
            Assert.HasCount(2, tokensOldMojang341);
            AssertOverrideApplied(
                tokensOldMojang341,
                "org.lwjgl:lwjgl-freetype:3.4.1-mojang-2.15.0.3",
                replacements["org.lwjgl:lwjgl-freetype:3.4.1"]!.AsObject());
            AssertOverrideApplied(
                tokensOldMojang341,
                "org.lwjgl:lwjgl-freetype:3.4.1-mojang-2.15.0.3:natives-windows",
                replacements["org.lwjgl:lwjgl-freetype:3.4.1:natives-windows"]!.AsObject());

            // 已含 2.15.0 的构建保持原条目，不重复替换
            var tokensPatched = Libraries.McLibListGetWithJson(JsonNode.Parse("""
            {
              "libraries": [
                {
                  "name": "org.lwjgl:lwjgl-freetype:3.4.3-mojang-2.15.0",
                  "downloads": { "artifact": { "path": "org/lwjgl/lwjgl-freetype/3.4.3-mojang-2.15.0/lwjgl-freetype-3.4.3-mojang-2.15.0.jar", "sha1": "already-core", "size": 7 } }
                },
                {
                  "name": "org.lwjgl:lwjgl-freetype:3.4.3-mojang-2.15.0:natives-windows",
                  "downloads": { "artifact": { "path": "org/lwjgl/lwjgl-freetype/3.4.3-mojang-2.15.0/lwjgl-freetype-3.4.3-mojang-2.15.0-natives-windows.jar", "sha1": "already-native", "size": 8 } }
                }
              ]
            }
            """)!.AsObject(), customMcFolder: tempRoot);
            Assert.HasCount(2, tokensPatched);
            var patchedCore = tokensPatched.Single(
                t => t.OriginalName == "org.lwjgl:lwjgl-freetype:3.4.3-mojang-2.15.0");
            Assert.AreEqual("already-core", patchedCore.Sha1);
            Assert.AreEqual(7L, patchedCore.size);
            var patchedNative = tokensPatched.Single(
                t => t.OriginalName == "org.lwjgl:lwjgl-freetype:3.4.3-mojang-2.15.0:natives-windows");
            Assert.AreEqual("already-native", patchedNative.Sha1);
            Assert.AreEqual(8L, patchedNative.size);

            // 旧格式 natives 条目（Name 不含 classifier）：从本地文件名反推并替换
            var tokensLegacy = Libraries.McLibListGetWithJson(JsonNode.Parse("""
            {
              "libraries": [
                {
                  "name": "org.lwjgl:lwjgl-freetype:3.4.2",
                  "natives": { "windows": "natives-windows" },
                  "downloads": {
                    "classifiers": {
                      "natives-windows": {
                        "path": "org/lwjgl/lwjgl-freetype/3.4.2/lwjgl-freetype-3.4.2-natives-windows.jar",
                        "url": "https://libraries.minecraft.net/org/lwjgl/lwjgl-freetype/3.4.2/lwjgl-freetype-3.4.2-natives-windows.jar",
                        "sha1": "old-native",
                        "size": 1
                      }
                    }
                  }
                }
              ]
            }
            """)!.AsObject(), customMcFolder: tempRoot);
            Assert.HasCount(1, tokensLegacy);
            AssertOverrideApplied(
                tokensLegacy,
                "org.lwjgl:lwjgl-freetype:3.4.3-mojang-2.15.0:natives-windows",
                replacements["org.lwjgl:lwjgl-freetype:3.4.3:natives-windows"]!.AsObject());
        }
        finally
        {
            ApplicationRuntime.Shutdown();
            ApplicationRuntime.ResetForTests();
            try
            {
                if (Directory.Exists(tempRoot))
                    Directory.Delete(tempRoot, true);
            }
            catch
            {
                // 临时目录清理失败不影响测试结论
            }
        }
    }

    private static void AssertValidArtifact(string key, JsonObject entry)
    {
        var sha1 = entry["sha1"]?.ToString() ?? "";
        Assert.AreEqual(40, sha1.Length, $"{key} 的 sha1 长度应为 40");
        Assert.IsTrue(sha1.All(Uri.IsHexDigit), $"{key} 的 sha1 不是十六进制：{sha1}");
        Assert.IsTrue(
            long.TryParse(entry["size"]?.ToString(), out var size) && size > 0,
            $"{key} 缺少有效的 size");
    }

    private static void AssertOverrideApplied(
        IEnumerable<Libraries.McLibToken> tokens,
        string expectedName,
        JsonObject expectedEntry)
    {
        var token = tokens.SingleOrDefault(t => t.OriginalName == expectedName);
        Assert.IsNotNull(token, $"库列表缺少替换后的条目：{expectedName}");
        Assert.AreEqual(expectedEntry["sha1"]!.ToString(), token.Sha1);
        Assert.AreEqual(expectedEntry["size"]!.GetValue<long>(), token.size);
        Assert.IsNotNull(token.Url);
        var parts = expectedName.Split(':');
        StringAssert.Contains(token.Url, $"{parts[0].Replace('.', '/')}/{parts[1]}/{parts[2]}");
        var expectedFileName = parts.Length > 3
            ? $"{parts[1]}-{parts[2]}-{parts[3]}.jar"
            : $"{parts[1]}-{parts[2]}.jar";
        StringAssert.EndsWith(token.LocalPath, expectedFileName);
    }

    private sealed class LauncherResourceStore : IResourceStore
    {
        private readonly Assembly _launcherAssembly = Assembly.Load("PCL.Launcher");

        public string GetImageRootUri() => "";

        public string GetImageUri(string imageName) => imageName;

        public Stream? GetResourceStream(string path)
        {
            var manifestName = "PCL." + path.Replace('\\', '/').TrimStart('/').Replace('/', '.');
            return _launcherAssembly.GetManifestResourceStream(manifestName);
        }
    }

    private static Libraries.McLibToken Token(string name)
    {
        return new Libraries.McLibToken { OriginalName = name };
    }

    private static JsonObject LoadReplacements()
    {
        var path = Path.Combine(
            GetRepositoryRoot(),
            "PCL.Launcher",
            "Resources",
            "lwjgl-native-overrides.json");
        Assert.IsTrue(File.Exists(path), $"缺少覆盖表：{path}");
        var replacements = JsonNode.Parse(File.ReadAllText(path))?["replacements"] as JsonObject;
        Assert.IsNotNull(replacements, "覆盖表缺少 replacements 对象");
        return replacements;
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
