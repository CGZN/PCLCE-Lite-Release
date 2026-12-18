using System.Globalization;
using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using PCL.Core.App.Localization;

namespace PCL;

/// <summary>版本文件备份的来源。</summary>
public enum VersionFileBackupKind
{
    /// <summary>「校验版本文件」写入前的备份。</summary>
    Sync,

    /// <summary>FreeType 一键升级写入前的备份。</summary>
    FreeTypeUpgrade,

    /// <summary>恢复旧备份前对当前文件的自动备份。</summary>
    PreRestore,

    /// <summary>补全文件时修复版本文件前的备份。</summary>
    Repair,

    /// <summary>旧版遗留的单份 <c>&lt;原版&gt;.json.pclbak</c>，只读识别，不参与轮转。</summary>
    Legacy
}

/// <summary>一份版本文件备份。</summary>
public sealed record VersionFileBackup(
    string Path,
    DateTimeOffset CreatedAt,
    VersionFileBackupKind Kind,
    long Size,
    int Sequence = 0);

/// <summary>
/// 原版版本文件的备份存储：备份放在版本目录的 <c>.pclbak</c> 子目录中，按时间与来源命名，
/// 只保留最近 <see cref="MaxBackups" /> 份；同时识别旧版遗留的单份 <c>&lt;原版&gt;.json.pclbak</c>。
/// </summary>
public static partial class VersionFileBackupStore
{
    /// <summary>备份目录中保留的最大份数（不含旧版遗留的单份备份）。</summary>
    public const int MaxBackups = 5;

    /// <summary>备份目录名，位于版本目录内，与 <c>&lt;原版&gt;.json</c> 同级。</summary>
    public const string BackupDirectoryName = ".pclbak";

    private const string LegacySuffix = ".pclbak";

    [GeneratedRegex(@"^(\d{8})-(\d{6})-(sync|freetype|pre-restore|repair)(?:-(\d+))?\.json$",
        RegexOptions.Compiled)]
    private static partial Regex BackupFileRegex();

    /// <summary>取得指定版本文件对应的备份目录。</summary>
    public static string GetBackupDirectory(string versionJsonPath)
    {
        var folder = System.IO.Path.GetDirectoryName(versionJsonPath);
        return System.IO.Path.Combine(folder ?? string.Empty, BackupDirectoryName);
    }

    /// <summary>
    /// 为 <paramref name="versionJsonPath" /> 创建一份备份（写入或恢复前调用）。文件不存在时返回 <c>null</c>。
    /// 创建成功后按保留份数轮转，绝不删除刚创建的备份。异常向上抛出，由调用方转成错误提示。
    /// </summary>
    public static VersionFileBackup? Create(
        string versionJsonPath,
        VersionFileBackupKind kind,
        DateTimeOffset? timestamp = null)
    {
        return _Create(versionJsonPath, kind, timestamp, null);
    }

    private static VersionFileBackup? _Create(
        string versionJsonPath,
        VersionFileBackupKind kind,
        DateTimeOffset? timestamp,
        string? protectedPath)
    {
        if (kind == VersionFileBackupKind.Legacy)
            throw new ArgumentOutOfRangeException(nameof(kind), kind, "Legacy 仅为旧备份的识别类型，不能用于创建");
        if (!File.Exists(versionJsonPath))
            return null;

        var directory = GetBackupDirectory(versionJsonPath);
        Directory.CreateDirectory(directory);
        var time = timestamp ?? DateTimeOffset.Now;
        var stamp = time.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
        var token = KindToken(kind);

        VersionFileBackup? created = null;
        for (var sequence = 1; sequence <= 999; sequence++)
        {
            var suffix = sequence == 1 ? string.Empty : $"-{sequence}";
            var path = System.IO.Path.Combine(directory, $"{stamp}-{token}{suffix}.json");
            if (File.Exists(path))
                continue;

            try
            {
                using var source = new FileStream(
                    versionJsonPath,
                    FileMode.Open,
                    FileAccess.Read,
                    FileShare.ReadWrite);
                using var target = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None);
                source.CopyTo(target);
                created = new VersionFileBackup(path, time, kind, target.Length, sequence);
            }
            catch
            {
                // 复制中断时清理残留的部分文件，避免留下看似有效的损坏备份
                try
                {
                    if (File.Exists(path))
                        File.Delete(path);
                }
                catch
                {
                    // 清理失败不掩盖原始异常
                }

                throw;
            }

            break;
        }

        if (created is null)
            throw new IOException("无法在同一秒内生成唯一的备份文件名");

        Prune(directory, created.Path, protectedPath);
        return created;
    }

    /// <summary>列出指定版本文件的全部备份（新到旧），包含旧版遗留的单份备份。</summary>
    public static IReadOnlyList<VersionFileBackup> List(string versionJsonPath)
    {
        var result = new List<VersionFileBackup>(ListDirectory(GetBackupDirectory(versionJsonPath)));
        var legacyPath = versionJsonPath + LegacySuffix;
        if (File.Exists(legacyPath))
        {
            var info = new FileInfo(legacyPath);
            result.Add(
                new VersionFileBackup(
                    legacyPath,
                    new DateTimeOffset(info.LastWriteTime),
                    VersionFileBackupKind.Legacy,
                    info.Length));
        }

        result.Sort(CompareNewestFirst);
        return result;
    }

    /// <summary>
    /// 读取并校验备份文件为版本文件 JSON；失败时返回 <c>null</c> 并给出原因。
    /// </summary>
    public static JsonObject? ReadJson(string path, out string? error)
    {
        error = null;
        try
        {
            if (!File.Exists(path))
            {
                error = Lang.Text("Instance.Backup.Restore.Error.Missing");
                return null;
            }

            var text = File.ReadAllText(path, Encoding.UTF8);
            if (JsonNode.Parse(text) is not JsonObject json
                || !(json["id"] is JsonValue
                     || json["libraries"] is JsonArray
                     || json["mainClass"] is JsonValue
                     || json["minecraftArguments"] is JsonValue))
            {
                error = Lang.Text("Instance.Backup.Restore.Error.Invalid");
                return null;
            }

            return json;
        }
        catch (Exception)
        {
            error = Lang.Text("Instance.Backup.Restore.Error.Invalid");
            return null;
        }
    }

    /// <summary>
    /// 用备份覆盖版本文件：先校验备份 JSON，再把当前文件（存在时）存为 <see cref="VersionFileBackupKind.PreRestore" />
    /// 备份，最后按原字节写回。成功返回 <c>null</c>，失败返回错误描述（不会改动当前文件）。
    /// </summary>
    public static string? Restore(string versionJsonPath, VersionFileBackup backup)
    {
        try
        {
            if (!File.Exists(backup.Path))
                return Lang.Text("Instance.Backup.Restore.Error.Missing");
            if (ReadJson(backup.Path, out var error) is null)
                return error ?? Lang.Text("Instance.Backup.Restore.Error.Invalid");

            // 先读出备份内容再生成 pre-restore 备份：恢复最旧的一份时，轮转会清理旧备份，
            // 必须在轮转前拿到待恢复数据，并保护所选备份不被本次轮转删除。
            var bytes = File.ReadAllBytes(backup.Path);

            var directory = System.IO.Path.GetDirectoryName(versionJsonPath);
            if (!string.IsNullOrEmpty(directory))
                Directory.CreateDirectory(directory);

            if (File.Exists(versionJsonPath))
                _Create(versionJsonPath, VersionFileBackupKind.PreRestore, null, backup.Path);

            var tempPath = versionJsonPath + ".tmp";
            try
            {
                File.WriteAllBytes(tempPath, bytes);
                File.Move(tempPath, versionJsonPath, true);
            }
            catch
            {
                try
                {
                    if (File.Exists(tempPath))
                        File.Delete(tempPath);
                }
                catch
                {
                    // 清理失败不掩盖原始异常
                }

                throw;
            }

            LauncherCommon.Log(
                $"[Version] 已从备份恢复版本文件：{versionJsonPath}（备份：{backup.Path}）");
            return null;
        }
        catch (Exception ex)
        {
            LauncherCommon.Log(ex, "恢复版本文件失败：" + versionJsonPath);
            return ex.Message;
        }
    }

    private static string KindToken(VersionFileBackupKind kind)
    {
        return kind switch
        {
            VersionFileBackupKind.Sync => "sync",
            VersionFileBackupKind.FreeTypeUpgrade => "freetype",
            VersionFileBackupKind.PreRestore => "pre-restore",
            VersionFileBackupKind.Repair => "repair",
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null)
        };
    }

    private static VersionFileBackupKind? ParseKind(string token)
    {
        return token switch
        {
            "sync" => VersionFileBackupKind.Sync,
            "freetype" => VersionFileBackupKind.FreeTypeUpgrade,
            "pre-restore" => VersionFileBackupKind.PreRestore,
            "repair" => VersionFileBackupKind.Repair,
            _ => null
        };
    }

    private static bool TryParseName(
        string fileName,
        out DateTimeOffset time,
        out VersionFileBackupKind kind,
        out int sequence)
    {
        time = default;
        kind = default;
        sequence = 0;
        var match = BackupFileRegex().Match(fileName);
        if (!match.Success)
            return false;
        if (!DateTime.TryParseExact(
                $"{match.Groups[1].Value}-{match.Groups[2].Value}",
                "yyyyMMdd-HHmmss",
                CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeLocal,
                out var local))
            return false;
        var parsedKind = ParseKind(match.Groups[3].Value);
        if (parsedKind is null)
            return false;
        if (match.Groups[4].Success
            && (!int.TryParse(match.Groups[4].Value, out sequence) || sequence < 2))
            return false;

        time = new DateTimeOffset(local);
        kind = parsedKind.Value;
        return true;
    }

    private static List<VersionFileBackup> ListDirectory(string directory)
    {
        var result = new List<VersionFileBackup>();
        if (!Directory.Exists(directory))
            return result;

        try
        {
            foreach (var file in Directory.EnumerateFiles(directory, "*.json"))
            {
                if (!TryParseName(
                        System.IO.Path.GetFileName(file),
                        out var time,
                        out var kind,
                        out var sequence))
                    continue;
                var info = new FileInfo(file);
                result.Add(new VersionFileBackup(file, time, kind, info.Length, sequence));
            }
        }
        catch (Exception ex)
        {
            LauncherCommon.Log(ex, "枚举版本文件备份失败：" + directory, LauncherLogLevel.Debug);
        }

        result.Sort(CompareNewestFirst);
        return result;
    }

    private static int CompareNewestFirst(VersionFileBackup left, VersionFileBackup right)
    {
        var byTime = right.CreatedAt.CompareTo(left.CreatedAt);
        if (byTime != 0)
            return byTime;
        var bySequence = right.Sequence.CompareTo(left.Sequence);
        return bySequence != 0
            ? bySequence
            : string.CompareOrdinal(right.Path, left.Path);
    }

    private static void Prune(string directory, string keepPath, string? protectedPath)
    {
        try
        {
            var backups = ListDirectory(directory);
            var excess = backups.Count - MaxBackups;
            for (var index = backups.Count - 1; index >= 0 && excess > 0; index--)
            {
                var path = backups[index].Path;
                if (IsSamePath(path, keepPath)
                    || (protectedPath is not null && IsSamePath(path, protectedPath)))
                    continue;
                try
                {
                    File.Delete(path);
                    excess--;
                }
                catch (Exception ex)
                {
                    LauncherCommon.Log(ex, "删除过期版本文件备份失败：" + path,
                        LauncherLogLevel.Debug);
                }
            }
        }
        catch (Exception ex)
        {
            LauncherCommon.Log(ex, "轮转版本文件备份失败：" + directory, LauncherLogLevel.Debug);
        }
    }

    private static bool IsSamePath(string left, string right)
    {
        return string.Equals(left, right, StringComparison.OrdinalIgnoreCase);
    }
}
