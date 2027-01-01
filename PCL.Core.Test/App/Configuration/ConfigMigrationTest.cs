using System;
using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using PCL.Core.App.Configuration;
using PCL.Core.App.Configuration.Storage;

namespace PCL.Core.Test.App.Configuration;

[TestClass]
public class ConfigMigrationTest
{
    private string _instanceDir = null!;

    [TestInitialize]
    public void Setup()
    {
        _instanceDir = Path.Combine(
            Path.GetTempPath(),
            "pcl-config-migration-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(_instanceDir, "PCL"));
    }

    [TestCleanup]
    public void Cleanup()
    {
        if (Directory.Exists(_instanceDir)) Directory.Delete(_instanceDir, true);
    }

    [TestMethod]
    public void Migrate_以实例配置文件为目标时应迁移且保留来源文件()
    {
        var setupIni = Path.Combine(_instanceDir, "PCL", "setup.ini");
        var configPath = Path.Combine(_instanceDir, "PCL", "config.v1.yml");
        File.WriteAllText(setupIni, "JvmArgs:-Xmx2G\n");

        var migrated = ConfigMigration.Migrate(
            configPath,
            [
                new ConfigMigration
                {
                    From = setupIni,
                    To = configPath,
                    OnMigration = (from, to) =>
                    {
                        var provider = new YamlFileProvider(to);
                        foreach (var line in File.ReadAllLines(from))
                        {
                            if (string.IsNullOrWhiteSpace(line)) continue;
                            var kv = line.Split(':', 2);
                            if (kv.Length != 2) continue;
                            provider.Set(kv[0], kv[1]);
                        }

                        provider.Sync();
                    }
                }
            ]);

        Assert.IsTrue(migrated);
        Assert.IsTrue(File.Exists(configPath));
        Assert.IsTrue(File.Exists(setupIni));

        var yaml = new YamlFileProvider(configPath);
        Assert.AreEqual("-Xmx2G", yaml.Get<string>("JvmArgs"));
    }

    [TestMethod]
    public void Migrate_以实例目录为目标时不应迁移()
    {
        var setupIni = Path.Combine(_instanceDir, "PCL", "setup.ini");
        var configPath = Path.Combine(_instanceDir, "PCL", "config.v1.yml");
        File.WriteAllText(setupIni, "JvmArgs:-Xmx2G\n");

        var migrated = ConfigMigration.Migrate(
            _instanceDir,
            [
                new ConfigMigration
                {
                    From = setupIni,
                    To = configPath,
                    OnMigration = (from, to) => File.Copy(from, to)
                }
            ]);

        Assert.IsFalse(migrated);
        Assert.IsFalse(File.Exists(configPath));
        Assert.IsTrue(File.Exists(setupIni));
    }
}
