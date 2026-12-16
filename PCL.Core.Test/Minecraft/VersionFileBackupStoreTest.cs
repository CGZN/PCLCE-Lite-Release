using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace PCL.Core.Test.Minecraft;

[TestClass]
public class VersionFileBackupStoreTest
{
    private string _root = null!;
    private string _jsonPath = null!;

    [TestInitialize]
    public void Setup()
    {
        _root = Path.Combine(
            Path.GetTempPath(),
            "pcl-version-backup-" + Guid.NewGuid().ToString("N"));
        var versionDir = Path.Combine(_root, "versions", "1.21.1");
        Directory.CreateDirectory(versionDir);
        _jsonPath = Path.Combine(versionDir, "1.21.1.json");
        File.WriteAllText(_jsonPath, """{"id":"1.21.1","libraries":[]}""");
    }

    [TestCleanup]
    public void Cleanup()
    {
        try
        {
            Directory.Delete(_root, true);
        }
        catch
        {
            // 忽略清理失败
        }
    }

    [TestMethod]
    public void Create_KeepsMultipleBackupsAndRotates()
    {
        var start = new DateTimeOffset(2026, 12, 16, 12, 0, 0, TimeSpan.FromHours(8));
        for (var i = 0; i < VersionFileBackupStore.MaxBackups + 2; i++)
        {
            var backup = VersionFileBackupStore.Create(
                _jsonPath,
                i % 2 == 0 ? VersionFileBackupKind.Sync : VersionFileBackupKind.FreeTypeUpgrade,
                start.AddSeconds(i));
            Assert.IsNotNull(backup);
        }

        var backups = VersionFileBackupStore.List(_jsonPath);
        Assert.HasCount(VersionFileBackupStore.MaxBackups, backups);
        Assert.AreEqual(VersionFileBackupKind.Sync, backups[0].Kind);
        Assert.IsTrue(backups[0].CreatedAt > backups[^1].CreatedAt);

        var backupDir = VersionFileBackupStore.GetBackupDirectory(_jsonPath);
        Assert.AreEqual(".pclbak", Path.GetFileName(backupDir));
        Assert.AreEqual(VersionFileBackupStore.MaxBackups, Directory.GetFiles(backupDir, "*.json").Length);
        Assert.IsFalse(File.Exists(Path.Combine(backupDir, "20261216-120000-sync.json")));
    }

    [TestMethod]
    public void Create_SameSecondGetsDistinctNames()
    {
        var time = new DateTimeOffset(2026, 12, 16, 12, 0, 0, TimeSpan.FromHours(8));
        var first = VersionFileBackupStore.Create(_jsonPath, VersionFileBackupKind.Sync, time);
        var second = VersionFileBackupStore.Create(_jsonPath, VersionFileBackupKind.Sync, time);

        Assert.IsNotNull(first);
        Assert.IsNotNull(second);
        Assert.AreNotEqual(first.Path, second.Path);
        Assert.HasCount(2, VersionFileBackupStore.List(_jsonPath));
    }

    [TestMethod]
    public void Restore_RestoresExactBytesAndCreatesPreRestoreBackup()
    {
        const string original = """{"id":"1.21.1","libraries":[{"name":"org.lwjgl:lwjgl-freetype:3.3.3"}]}""";
        File.WriteAllText(_jsonPath, original, new UTF8Encoding(false));
        var backup = VersionFileBackupStore.Create(_jsonPath, VersionFileBackupKind.Sync);
        Assert.IsNotNull(backup);

        const string updated = """{"id":"1.21.1","libraries":[{"name":"org.lwjgl:lwjgl-freetype:3.4.3"}]}""";
        File.WriteAllText(_jsonPath, updated, new UTF8Encoding(false));

        var error = VersionFileBackupStore.Restore(_jsonPath, backup);

        Assert.IsNull(error);
        Assert.AreEqual(original, File.ReadAllText(_jsonPath));
        var backups = VersionFileBackupStore.List(_jsonPath);
        Assert.HasCount(2, backups);
        Assert.IsTrue(backups.Any(b => b.Kind == VersionFileBackupKind.Sync && b.Path == backup.Path));
        Assert.IsTrue(backups.Any(b => b.Kind == VersionFileBackupKind.PreRestore));
        Assert.AreEqual(
            updated,
            File.ReadAllText(backups.Single(b => b.Kind == VersionFileBackupKind.PreRestore).Path));
    }

    [TestMethod]
    public void Restore_RejectsInvalidBackupWithoutTouchingCurrentFile()
    {
        const string current = """{"id":"1.21.1","libraries":[{"name":"keep"}]}""";
        File.WriteAllText(_jsonPath, current);
        var badPath = Path.Combine(_root, "bad-backup.json");
        File.WriteAllText(badPath, "{ not json");
        var bad = new VersionFileBackup(badPath, DateTimeOffset.Now, VersionFileBackupKind.Sync, 10);

        var error = VersionFileBackupStore.Restore(_jsonPath, bad);

        Assert.IsNotNull(error);
        Assert.AreEqual(current, File.ReadAllText(_jsonPath));
        Assert.IsEmpty(VersionFileBackupStore.List(_jsonPath));
    }

    [TestMethod]
    public void Restore_RejectsMissingBackup()
    {
        var missing = new VersionFileBackup(
            Path.Combine(_root, "missing.json"),
            DateTimeOffset.Now,
            VersionFileBackupKind.Sync,
            0);

        Assert.IsNotNull(VersionFileBackupStore.Restore(_jsonPath, missing));
    }

    [TestMethod]
    public void List_IncludesLegacySingleBackupButDoesNotRotateIt()
    {
        var legacyPath = _jsonPath + ".pclbak";
        File.WriteAllText(legacyPath, """{"id":"1.21.1","libraries":[]}""");

        var start = new DateTimeOffset(2026, 12, 16, 12, 0, 0, TimeSpan.FromHours(8));
        for (var i = 0; i < VersionFileBackupStore.MaxBackups + 2; i++)
            VersionFileBackupStore.Create(_jsonPath, VersionFileBackupKind.Sync, start.AddSeconds(i));

        var backups = VersionFileBackupStore.List(_jsonPath);

        Assert.IsTrue(File.Exists(legacyPath), "旧版单份备份不参与轮转，不应被删除");
        Assert.IsTrue(backups.Any(b => b.Kind == VersionFileBackupKind.Legacy && b.Path == legacyPath));
        Assert.AreEqual(VersionFileBackupStore.MaxBackups + 1, backups.Count);
    }

    [TestMethod]
    public void List_SameSecondBackupsShouldSortBySequenceNewestFirst()
    {
        var time = new DateTimeOffset(2026, 12, 16, 12, 0, 0, TimeSpan.FromHours(8));
        var first = VersionFileBackupStore.Create(_jsonPath, VersionFileBackupKind.Sync, time);
        var second = VersionFileBackupStore.Create(_jsonPath, VersionFileBackupKind.Sync, time);
        var third = VersionFileBackupStore.Create(_jsonPath, VersionFileBackupKind.Sync, time);

        var backups = VersionFileBackupStore.List(_jsonPath);

        Assert.HasCount(3, backups);
        Assert.AreEqual(third!.Path, backups[0].Path);
        Assert.AreEqual(second!.Path, backups[1].Path);
        Assert.AreEqual(first!.Path, backups[2].Path);
        Assert.AreEqual(3, backups[0].Sequence);
    }

    [TestMethod]
    public void Create_UsesGregorianFileNamesUnderNonGregorianCalendar()
    {
        var previousCulture = CultureInfo.CurrentCulture;
        try
        {
            var culture = new CultureInfo("th-TH");
            culture.DateTimeFormat.Calendar = new ThaiBuddhistCalendar();
            CultureInfo.CurrentCulture = culture;

            var time = new DateTimeOffset(2026, 12, 16, 12, 0, 0, TimeSpan.FromHours(8));
            var backup = VersionFileBackupStore.Create(_jsonPath, VersionFileBackupKind.Sync, time);

            Assert.IsNotNull(backup);
            Assert.AreEqual("20261216-120000-sync.json", Path.GetFileName(backup.Path));
            Assert.AreEqual(time, VersionFileBackupStore.List(_jsonPath).Single().CreatedAt);
        }
        finally
        {
            CultureInfo.CurrentCulture = previousCulture;
        }
    }

    [TestMethod]
    public void Restore_OldestBackupShouldNotBePrunedBeforeUse()
    {
        var start = new DateTimeOffset(2026, 12, 16, 12, 0, 0, TimeSpan.FromHours(8));
        string? oldestContent = null;
        for (var i = 0; i < VersionFileBackupStore.MaxBackups; i++)
        {
            var content = $$"""{"id":"1.21.1","libraries":[{"name":"com.example:lib:{{i}}"}]}""";
            File.WriteAllText(_jsonPath, content, new UTF8Encoding(false));
            VersionFileBackupStore.Create(_jsonPath, VersionFileBackupKind.Sync, start.AddSeconds(i));
            if (i == 0)
                oldestContent = content;
        }

        var before = VersionFileBackupStore.List(_jsonPath);
        Assert.HasCount(VersionFileBackupStore.MaxBackups, before);
        var oldest = before[^1];
        Assert.AreEqual(start, oldest.CreatedAt);

        var newestContent = File.ReadAllText(_jsonPath);
        var error = VersionFileBackupStore.Restore(_jsonPath, oldest);

        Assert.IsNull(error);
        Assert.AreEqual(oldestContent, File.ReadAllText(_jsonPath));
        Assert.IsTrue(File.Exists(oldest.Path), "所选备份不应在恢复过程中被轮转删除");
        var after = VersionFileBackupStore.List(_jsonPath);
        Assert.HasCount(VersionFileBackupStore.MaxBackups, after, "恢复后仍应保持在保留份数上限内");
        Assert.IsTrue(after.Any(b => b.Path == oldest.Path));
        var preRestore = after.Single(b => b.Kind == VersionFileBackupKind.PreRestore);
        Assert.AreEqual(newestContent, File.ReadAllText(preRestore.Path));
    }

    [TestMethod]
    public void ReadJson_RejectsWrongValueTypes()
    {
        var wrongTypePath = Path.Combine(_root, "wrong-type.json");
        File.WriteAllText(wrongTypePath, """{"libraries":"oops"}""");

        Assert.IsNull(VersionFileBackupStore.ReadJson(wrongTypePath, out var error));
        Assert.IsFalse(string.IsNullOrEmpty(error));
    }

    [TestMethod]
    public void ReadJson_ReturnsNullForInvalidContent()
    {
        var badPath = Path.Combine(_root, "invalid.json");
        File.WriteAllText(badPath, """{"hello":"world"}""");

        Assert.IsNull(VersionFileBackupStore.ReadJson(badPath, out var error));
        Assert.IsFalse(string.IsNullOrEmpty(error));

        Assert.IsNotNull(VersionFileBackupStore.ReadJson(_jsonPath, out var okError));
        Assert.IsNull(okError);
    }
}
