using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace PCL.Core.Test.Minecraft;

/// <summary>
/// 版本 JSON 中 <c>logging</c> 官方日志配置的解析、校验与回退行为。
/// </summary>
[TestClass]
public class LoggingConfigTest
{
    private const string ConfigContent = "<Configuration status=\"WARN\"/>";
    private const string ConfigId = "client-1.12.xml";

    [TestMethod]
    public void MissingLoggingConfigShouldDegradeGracefully()
    {
        using var env = new TestEnvironment("""
        {
          "id": "1.20.1",
          "libraries": []
        }
        """);

        var instance = env.Instance;
        Assert.IsNull(LoggingConfig.GetClientConfig(instance));
        Assert.IsNull(LoggingConfig.GetFileName(instance));
        Assert.IsNull(LoggingConfig.GetLocalPath(instance));
        Assert.IsFalse(LoggingConfig.IsReady(instance));
        Assert.IsNull(LoggingConfig.GetArgument(instance));
        Assert.IsNull(LoggingConfig.CreateDownloadFile(instance));
        Assert.IsFalse(LoggingConfig.TryEnsure(instance));
    }

    [TestMethod]
    public void LoggingConfigFieldsShouldBeParsedFromInstanceJson()
    {
        var hash = Sha1(ConfigContent);
        using var env = new TestEnvironment(BuildLoggingJson(hash, Encoding.UTF8.GetByteCount(ConfigContent)));

        var instance = env.Instance;
        Assert.IsNotNull(LoggingConfig.GetClientConfig(instance));
        Assert.AreEqual(ConfigId, LoggingConfig.GetFileName(instance));

        var expectedPath = Path.Combine(env.Root, "assets", "log_configs", ConfigId);
        Assert.AreEqual(expectedPath, LoggingConfig.GetLocalPath(instance));
        Assert.IsFalse(LoggingConfig.IsReady(instance), "本地还没有配置文件时不算就绪");
        Assert.IsNull(LoggingConfig.GetArgument(instance));
        Assert.IsNotNull(LoggingConfig.CreateDownloadFile(instance), "未就绪时应生成下载项");
    }

    [TestMethod]
    public void MissingDownloadUrlShouldFailWithoutThrowing()
    {
        using var env = new TestEnvironment("""
        {
          "id": "1.20.1",
          "logging": {
            "client": {
              "argument": "-Dlog4j.configurationFile=${path}",
              "file": {
                "id": "client-1.12.xml",
                "sha1": "0000000000000000000000000000000000000000",
                "size": 1
              }
            }
          }
        }
        """);

        Assert.AreEqual(ConfigId, LoggingConfig.GetFileName(env.Instance));
        Assert.IsFalse(LoggingConfig.IsReady(env.Instance));
        Assert.IsNull(LoggingConfig.CreateDownloadFile(env.Instance), "缺少下载地址时不生成下载项");
        Assert.IsFalse(LoggingConfig.TryEnsure(env.Instance));
    }

    [TestMethod]
    public void IsReadyShouldValidateHashAndExposeArgumentOnlyWhenReady()
    {
        var hash = Sha1(ConfigContent);
        var size = Encoding.UTF8.GetByteCount(ConfigContent);
        using var env = new TestEnvironment(BuildLoggingJson(hash, size));

        var instance = env.Instance;
        var localPath = LoggingConfig.GetLocalPath(instance)!;
        Directory.CreateDirectory(Path.GetDirectoryName(localPath)!);

        // 内容与声明不符：校验失败，不把坏配置交给 JVM，并重新进入待下载列表
        File.WriteAllText(localPath, "tampered");
        Assert.IsFalse(LoggingConfig.IsReady(instance));
        Assert.IsNull(LoggingConfig.GetArgument(instance));
        Assert.IsNotNull(LoggingConfig.CreateDownloadFile(instance));

        // 写回正确内容：校验通过，参数替换 ${path} 且路径加引号
        File.WriteAllText(localPath, ConfigContent);
        Assert.IsTrue(LoggingConfig.IsReady(instance));
        Assert.AreEqual(
            $"-Dlog4j.configurationFile=\"{localPath}\"",
            LoggingConfig.GetArgument(instance));
        Assert.IsNull(LoggingConfig.CreateDownloadFile(instance), "已就绪时不应再生成下载项");
        Assert.IsTrue(LoggingConfig.TryEnsure(instance));
    }

    [TestMethod]
    public void IsReadyShouldRejectSizeMismatchWhenOnlySizeIsDeclared()
    {
        using var env = new TestEnvironment("""
        {
          "id": "1.20.1",
          "logging": {
            "client": {
              "argument": "-Dlog4j.configurationFile=${path}",
              "file": {
                "id": "client-1.12.xml",
                "size": 30,
                "url": "https://example.invalid/log4j.xml"
              }
            }
          }
        }
        """);

        var instance = env.Instance;
        var localPath = LoggingConfig.GetLocalPath(instance)!;
        Directory.CreateDirectory(Path.GetDirectoryName(localPath)!);

        File.WriteAllText(localPath, "short");
        Assert.IsFalse(LoggingConfig.IsReady(instance), "仅声明大小时应按大小校验");
        Assert.IsNull(LoggingConfig.GetArgument(instance));

        File.WriteAllText(localPath, new string('x', 30));
        Assert.IsTrue(LoggingConfig.IsReady(instance));
        Assert.IsNotNull(LoggingConfig.GetArgument(instance));
    }

    [TestMethod]
    public void LocalPathShouldBeNullWhenMinecraftFolderMissing()
    {
        var hash = Sha1(ConfigContent);
        using var env = new TestEnvironment(BuildLoggingJson(hash, Encoding.UTF8.GetByteCount(ConfigContent)));
        var previous = GameFolders.mcFolderSelected;
        try
        {
            GameFolders.mcFolderSelected = null;
            Assert.IsNull(LoggingConfig.GetLocalPath(env.Instance));
            Assert.IsFalse(LoggingConfig.IsReady(env.Instance));
            Assert.IsNull(LoggingConfig.GetArgument(env.Instance));
            Assert.IsNull(LoggingConfig.CreateDownloadFile(env.Instance));
            Assert.IsFalse(LoggingConfig.TryEnsure(env.Instance));
        }
        finally
        {
            GameFolders.mcFolderSelected = previous;
        }
    }

    private static string BuildLoggingJson(string sha1, long size)
    {
        return $$"""
        {
          "id": "1.20.1",
          "logging": {
            "client": {
              "argument": "-Dlog4j.configurationFile=${path}",
              "file": {
                "id": "{{ConfigId}}",
                "sha1": "{{sha1}}",
                "size": {{size}},
                "url": "https://example.invalid/log4j.xml"
              }
            }
          }
        }
        """;
    }

    private static string Sha1(string content)
    {
        return Convert.ToHexString(SHA1.HashData(Encoding.UTF8.GetBytes(content))).ToLowerInvariant();
    }

    private sealed class TestEnvironment : IDisposable
    {
        private readonly string? _previousSelectedFolder;
        private readonly string? _previousMinecraftFolder;

        public TestEnvironment(string instanceJson)
        {
            _previousSelectedFolder = GameFolders.mcFolderSelected;
            _previousMinecraftFolder = LauncherPaths.MinecraftFolder;

            Root = Path.Combine(Path.GetTempPath(), "pcl-logging-test-" + Guid.NewGuid().ToString("N"));
            var instanceDirectory = Path.Combine(Root, "versions", "1.20.1");
            Directory.CreateDirectory(instanceDirectory);
            File.WriteAllText(Path.Combine(instanceDirectory, "1.20.1.json"), instanceJson);
            Instance = new McInstance(instanceDirectory);
            GameFolders.mcFolderSelected = Root + Path.DirectorySeparatorChar;
        }

        public string Root { get; }

        public McInstance Instance { get; }

        public void Dispose()
        {
            GameFolders.mcFolderSelected = _previousSelectedFolder;
            LauncherPaths.MinecraftFolder = _previousMinecraftFolder;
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
