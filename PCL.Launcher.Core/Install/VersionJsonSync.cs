using System.Text;
using System.Text.Json.Nodes;
using PCL.Core.App.Localization;
using PCL.Core.IO;
using PCL.Network;

namespace PCL;

/// <summary>版本文件与原版清单对比的结果。</summary>
public enum VersionJsonSyncState
{
    /// <summary>本地内容已与官方一致。</summary>
    UpToDate,

    /// <summary>存在可同步的差异。</summary>
    HasChanges,

    /// <summary>无法定位原版版本或官方文件，只能重装。</summary>
    Unavailable
}

/// <summary>版本文件同步的检查结果。</summary>
public sealed class VersionJsonSyncResult
{
    public required VersionJsonSyncState State { get; init; }

    /// <summary>该实例最终继承的原版版本名。</summary>
    public string VanillaName { get; init; } = "";

    /// <summary>差异条目，形如 <c>libraries  org.lwjgl:lwjgl-freetype  3.3.3 → 3.4.3</c>。</summary>
    public IReadOnlyList<string> Changes { get; init; } = [];

    /// <summary>写入用的完整 JSON；只有 <see cref="VersionJsonSyncState.HasChanges" /> 时非空。</summary>
    public JsonObject? UpdatedJson { get; init; }

    /// <summary>原版版本文件在磁盘上的路径。</summary>
    public string? LocalPath { get; init; }

    /// <summary>不可用时的原因描述。</summary>
    public string? Reason { get; init; }
}

/// <summary>
/// 原版版本文件的校验与更新。
/// <para>
/// 版本文件是安装时落盘的副本，启动器不会在启动时重新拉取，因此 Mojang 事后修补的库版本
/// （例如 Minecraft2Shell 修复后的 lwjgl-freetype）不会自动生效。这里提供一次用户主动触发的对比，
/// 只同步 <c>libraries</c>、<c>assetIndex</c>、<c>downloads</c>、<c>logging</c> 四个字段，
/// 保留加载器、<c>inheritsFrom</c> 与其余个人改动。比较范围与写入范围一致：四个字段内全部子字段
/// （含库条目的 sha1、rules 等）都会出现在差异里。
/// </para>
/// </summary>
public static class VersionJsonSync
{
    private const string ManifestUrl = "https://launchermeta.mojang.com/mc/game/version_manifest.json";

    /// <summary>只同步这些字段，其余内容原样保留。</summary>
    private static readonly string[] SyncFields = ["libraries", "assetIndex", "downloads", "logging"];

    /// <summary>差异条目的展示上限，超出部分只给数量。</summary>
    private const int MaxChangeLines = 12;

    /// <summary>对比本地版本文件与官方清单。会联网，需在工作线程调用。</summary>
    public static VersionJsonSyncResult Check(McInstance instance)
    {
        try
        {
            return _CheckCore(instance);
        }
        catch (Exception ex)
        {
            LauncherCommon.Log(ex, "版本文件同步：对比失败");
            return new VersionJsonSyncResult
            {
                State = VersionJsonSyncState.Unavailable,
                Reason = ex.Message
            };
        }
    }

    private static VersionJsonSyncResult _CheckCore(McInstance instance)
    {
        var vanillaName = _GetVanillaName(instance);
        if (string.IsNullOrWhiteSpace(vanillaName))
            return new VersionJsonSyncResult
            {
                State = VersionJsonSyncState.Unavailable,
                Reason = Lang.Text("Instance.Overall.SyncVersionJson.Reason.NoVanilla")
            };

        var localPath = _GetLocalPath(vanillaName);
        if (localPath is null || !File.Exists(localPath))
            return new VersionJsonSyncResult
            {
                State = VersionJsonSyncState.Unavailable,
                VanillaName = vanillaName,
                Reason = Lang.Text("Instance.Overall.SyncVersionJson.Reason.NoLocalJson", vanillaName)
            };

        var localJson = (JsonObject)LauncherCommon.GetJson(Files.ReadAllTextOrEmpty(localPath));
        var versionUrl = _FindVersionUrl(vanillaName);
        if (versionUrl is null)
            return new VersionJsonSyncResult
            {
                State = VersionJsonSyncState.Unavailable,
                VanillaName = vanillaName,
                LocalPath = localPath,
                Reason = Lang.Text("Instance.Overall.SyncVersionJson.Reason.NotFoundInManifest", vanillaName)
            };

        var officialJson = _FetchJson(versionUrl);
        var versionChanges = Diff(localJson, officialJson);
        LauncherCommon.Log(
            $"[Version] {vanillaName} 版本文件对比完成，差异 {versionChanges.Count} 项",
            LauncherLogLevel.Developer);
        if (versionChanges.Count == 0)
            return new VersionJsonSyncResult
            {
                State = VersionJsonSyncState.UpToDate,
                VanillaName = vanillaName,
                LocalPath = localPath
            };

        var changes = CapChanges(versionChanges);

        return new VersionJsonSyncResult
        {
            State = VersionJsonSyncState.HasChanges,
            VanillaName = vanillaName,
            Changes = changes,
            UpdatedJson = _BuildUpdated(localJson, officialJson),
            LocalPath = localPath
        };
    }

    /// <summary>
    /// 写入更新后的版本文件。写入前在版本目录的 <c>.pclbak</c> 子目录保留一份带时间戳的备份
    /// （保留最近 <see cref="VersionFileBackupStore.MaxBackups" /> 份），正式写入采用先写临时文件再替换。
    /// 成功返回 <c>null</c>，失败返回错误描述。
    /// </summary>
    public static string? Apply(
        VersionJsonSyncResult result,
        VersionFileBackupKind backupKind = VersionFileBackupKind.Sync)
    {
        if (result.UpdatedJson is null || string.IsNullOrWhiteSpace(result.LocalPath))
            return Lang.Text("Instance.Overall.SyncVersionJson.Reason.NothingToApply");

        var tempPath = result.LocalPath + ".tmp";
        try
        {
            var backupPath = VersionFileBackupStore.Create(result.LocalPath, backupKind)?.Path;

            // 与原版写入惯例一致：无 BOM 的 UTF-8；先写临时文件再替换，避免中途失败留下半截文件
            Files.WriteAllText(tempPath, result.UpdatedJson.ToString(), new UTF8Encoding(false));
            File.Move(tempPath, result.LocalPath, true);
            LauncherCommon.Log(
                $"[Version] 已更新版本文件：{result.LocalPath}（备份：{backupPath ?? "无"}）");
            return null;
        }
        catch (Exception ex)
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

            LauncherCommon.Log(ex, "更新版本文件失败：" + result.LocalPath);
            return ex.Message;
        }
    }

    /// <summary>沿继承链解析实例对应的最底层原版版本名。</summary>
    public static string? ResolveVanillaName(McInstance instance) => _GetVanillaName(instance);

    /// <summary>取得指定原版版本名对应的本地版本文件路径。</summary>
    public static string? GetVanillaJsonPath(string vanillaName) => _GetLocalPath(vanillaName);

    /// <summary>
    /// 读取实例当前生效的 <c>lwjgl-freetype</c> 版本；低于安全版本（3.4）且未被原生库覆盖表替换为 <c>-mojang-</c>
    /// 修补版时返回声明版本，否则返回 <c>null</c>。不联网，用于实例页显示升级入口。
    /// </summary>
    public static string? GetOutdatedFreeTypeVersion(McInstance instance)
    {
        try
        {
            var libraries = Libraries.McLibListGet(instance, false);
            var declaredVersion = SecurityDetection.GetLibraryVersion(libraries, "org.lwjgl", "lwjgl-freetype");
            if (string.IsNullOrWhiteSpace(declaredVersion))
                return null;
            if (SecurityDetection.GetPatchedLibraryVersion(libraries, "org.lwjgl", "lwjgl-freetype") is not null)
                return null;
            if (!SecurityDetection.TryParseVersion(declaredVersion, out var version))
                return null;
            return version < SecurityDetection.FreeTypeSafeVersion ? declaredVersion : null;
        }
        catch (Exception ex)
        {
            LauncherCommon.Log(ex, "FreeType 升级：检测实例版本失败", LauncherLogLevel.Debug);
            return null;
        }
    }

    /// <summary>
    /// 检查最底层原版版本文件中的 <c>org.lwjgl:lwjgl-freetype</c> 是否可升级到官方修补版本。
    /// 会联网，需在工作线程调用。
    /// </summary>
    public static VersionJsonSyncResult CheckFreeTypeUpgrade(McInstance instance)
    {
        try
        {
            return _CheckFreeTypeCore(instance);
        }
        catch (Exception ex)
        {
            LauncherCommon.Log(ex, "FreeType 升级：检查失败");
            return new VersionJsonSyncResult
            {
                State = VersionJsonSyncState.Unavailable,
                Reason = ex.Message
            };
        }
    }

    private static VersionJsonSyncResult _CheckFreeTypeCore(McInstance instance)
    {
        var vanillaName = _GetVanillaName(instance);
        if (string.IsNullOrWhiteSpace(vanillaName))
            return new VersionJsonSyncResult
            {
                State = VersionJsonSyncState.Unavailable,
                Reason = Lang.Text("Instance.Overall.SyncVersionJson.Reason.NoVanilla")
            };

        var localPath = _GetLocalPath(vanillaName);
        if (localPath is null || !File.Exists(localPath))
            return new VersionJsonSyncResult
            {
                State = VersionJsonSyncState.Unavailable,
                VanillaName = vanillaName,
                Reason = Lang.Text("Instance.Overall.SyncVersionJson.Reason.NoLocalJson", vanillaName)
            };

        var localJson = (JsonObject)LauncherCommon.GetJson(Files.ReadAllTextOrEmpty(localPath));
        var localVersions = _GetFreeTypeVersions(localJson);
        if (localVersions.Count == 0)
            return new VersionJsonSyncResult
            {
                State = VersionJsonSyncState.Unavailable,
                VanillaName = vanillaName,
                LocalPath = localPath,
                Reason = Lang.Text("Instance.Overall.FreeTypeUpgrade.Reason.NotInVanilla")
            };
        if (localVersions.All(version =>
                SecurityDetection.TryParseVersion(version, out var parsed)
                && parsed >= SecurityDetection.FreeTypeSafeVersion))
            return new VersionJsonSyncResult
            {
                State = VersionJsonSyncState.UpToDate,
                VanillaName = vanillaName,
                LocalPath = localPath
            };

        var versionUrl = _FindVersionUrl(vanillaName);
        if (versionUrl is null)
            return new VersionJsonSyncResult
            {
                State = VersionJsonSyncState.Unavailable,
                VanillaName = vanillaName,
                LocalPath = localPath,
                Reason = Lang.Text("Instance.Overall.SyncVersionJson.Reason.NotFoundInManifest", vanillaName)
            };

        var officialJson = _FetchJson(versionUrl);
        var updatedJson = BuildFreeTypeUpgrade(localJson, officialJson, out var changes);
        if (updatedJson is null || changes.Count == 0)
            return new VersionJsonSyncResult
            {
                State = VersionJsonSyncState.Unavailable,
                VanillaName = vanillaName,
                LocalPath = localPath,
                Reason = Lang.Text("Instance.Overall.FreeTypeUpgrade.Reason.NoOfficial")
            };

        LauncherCommon.Log(
            $"[Version] {vanillaName} FreeType 升级检查完成：{string.Join("; ", changes)}",
            LauncherLogLevel.Developer);
        return new VersionJsonSyncResult
        {
            State = VersionJsonSyncState.HasChanges,
            VanillaName = vanillaName,
            Changes = changes,
            UpdatedJson = updatedJson,
            LocalPath = localPath
        };
    }

    /// <summary>
    /// 只把 <c>libraries</c> 中 <c>org.lwjgl:lwjgl-freetype</c> 整组条目（含各平台 classifier）替换为官方 JSON 中的对应条目，
    /// 其余库、其他字段、加载器与 <c>inheritsFrom</c> 原样保留，不修改入参。本地版本全部不低于 3.4、本地或官方没有该库、
    /// 或官方不含任何不低于 3.4 的条目时返回 <c>null</c>。
    /// </summary>
    internal static JsonObject? BuildFreeTypeUpgrade(JsonObject local, JsonObject official, out List<string> changes)
    {
        changes = [];
        if (local["libraries"] is not JsonArray sourceLibraries
            || official["libraries"] is not JsonArray officialLibraries)
            return null;

        var officialEntries = new List<JsonObject>();
        foreach (var node in officialLibraries)
            if (node is JsonObject library && _IsFreeTypeLibrary(library))
                officialEntries.Add(library);
        if (officialEntries.Count == 0)
            return null;

        var localVersions = _GetFreeTypeVersions(local);
        if (localVersions.Count == 0)
            return null;
        if (localVersions.All(version =>
                SecurityDetection.TryParseVersion(version, out var parsed)
                && parsed >= SecurityDetection.FreeTypeSafeVersion))
            return null;

        var officialVersions = _GetFreeTypeVersions(official);
        if (!officialVersions.Any(version =>
                SecurityDetection.TryParseVersion(version, out var parsed)
                && parsed >= SecurityDetection.FreeTypeSafeVersion))
            return null;

        var updated = (JsonObject)local.DeepClone();
        var libraries = (JsonArray)updated["libraries"]!;
        var newLibraries = new JsonArray();
        var replaced = false;
        foreach (var node in libraries)
        {
            if (node is JsonObject library && _IsFreeTypeLibrary(library))
            {
                if (!replaced)
                {
                    foreach (var entry in officialEntries)
                        newLibraries.Add(entry.DeepClone());
                    replaced = true;
                }
                continue;
            }

            newLibraries.Add(node?.DeepClone());
        }

        if (!replaced)
            return null;

        updated["libraries"] = newLibraries;
        changes.Add($"lwjgl-freetype  {string.Join("/", localVersions)} → {string.Join("/", officialVersions)}");
        return updated;
    }

    /// <summary>读取 JSON 中所有 <c>org.lwjgl:lwjgl-freetype</c> 条目的声明版本（去重保序）。</summary>
    private static List<string> _GetFreeTypeVersions(JsonObject json)
    {
        var versions = new List<string>();
        if (json["libraries"] is not JsonArray libraries)
            return versions;
        foreach (var node in libraries)
        {
            if (node is not JsonObject library || !_IsFreeTypeLibrary(library))
                continue;
            var name = library["name"]?.ToString();
            if (string.IsNullOrWhiteSpace(name))
                continue;
            var version = name.Split(':')[2];
            if (!string.IsNullOrWhiteSpace(version)
                && !versions.Contains(version, StringComparer.OrdinalIgnoreCase))
                versions.Add(version);
        }

        return versions;
    }

    private static bool _IsFreeTypeLibrary(JsonObject library)
    {
        var name = library["name"]?.ToString();
        if (string.IsNullOrWhiteSpace(name))
            return false;
        var parts = name.Split(':');
        return parts.Length >= 3
               && parts[0].Equals("org.lwjgl", StringComparison.OrdinalIgnoreCase)
               && parts[1].Equals("lwjgl-freetype", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// 安装完成后检查 <c>lwjgl-freetype</c> 是否仍是受影响版本。
    /// 正常情况下新装实例会拿到官方最新的版本文件，这里只用于发现镜像或缓存返回了过期内容的情况。
    /// </summary>
    public static void WarnIfFreeTypeOutdated(McInstance instance)
    {
        try
        {
            if (!instance.IsLoaded)
                instance.Load();
            if (instance.releaseTime < SecurityDetection.FreeTypeRangeStart)
                return;

            var declaredVersion = GetOutdatedFreeTypeVersion(instance);
            if (declaredVersion is null)
                return;

            LauncherCommon.Log(
                $"警告：[Security] {instance.Name} 的版本文件中 lwjgl-freetype 仍为 {declaredVersion}，" +
                "该版本受 Minecraft2Shell 影响，建议重装该版本或在实例页更新版本文件");
        }
        catch (Exception ex)
        {
            LauncherCommon.Log(ex, "安装后检查 lwjgl-freetype 版本失败", LauncherLogLevel.Debug);
        }
    }

    /// <summary>沿继承链找到最底层的原版版本名；最多向上查找 16 层，仍未到达根时返回当前祖先。</summary>
    private static string? _GetVanillaName(McInstance instance)
    {
        try
        {
            var current = instance;
            for (var depth = 0; depth < 16; depth++)
            {
                var parent = current.InheritInstanceName;
                if (string.IsNullOrWhiteSpace(parent) || parent == current.Name)
                    return current.Name;
                current = new McInstance(parent);
            }

            return current.Name;
        }
        catch (Exception ex)
        {
            LauncherCommon.Log(ex, "版本文件同步：解析原版版本名失败", LauncherLogLevel.Debug);
            return null;
        }
    }

    private static string? _GetLocalPath(string vanillaName)
    {
        var folder = LauncherPaths.MinecraftFolder;
        return string.IsNullOrWhiteSpace(folder)
            ? null
            : Path.Combine(folder, "versions", vanillaName, vanillaName + ".json");
    }

    private static string? _FindVersionUrl(string versionId)
    {
        var manifest = _FetchJson(ManifestUrl);
        foreach (var node in manifest["versions"]?.AsArray() ?? [])
        {
            if (node?["id"]?.ToString() != versionId)
                continue;
            var url = node["url"]?.ToString();
            if (!string.IsNullOrWhiteSpace(url))
                return url;
        }

        return null;
    }

    private static JsonObject _FetchJson(string url)
    {
        var sources = GameDownload.DlSourceLauncherOrMetaGet(url).ToList();
        if (sources.Count == 0)
            throw new Exception(Lang.Text("Minecraft.Download.Error.NoJsonDownloadAddress"));

        return (JsonObject)Requester.FetchJson(
            sources[0],
            new RequestParam
            {
                FallbackUrl = sources.Count > 1 ? sources[1] : null,
                Timeout = 30000,
                Retries = 2
            });
    }

    /// <summary>对比四个同步字段，产出可直接展示的差异条目（纯函数，供联网检查与单元测试使用）。</summary>
    internal static List<string> Diff(JsonObject local, JsonObject official)
    {
        var changes = new List<string>();
        foreach (var field in SyncFields)
        {
            if (string.Equals(field, "libraries", StringComparison.Ordinal))
                _DiffLibraries(local, official, changes);
            else
                _DiffNode(field, local[field], official[field], changes);
        }

        return changes;
    }

    /// <summary>
    /// 对比两份完整版本文件（例如当前文件与备份），用于恢复前的差异摘要。
    /// 四个同步字段优先，其余字段按名称排序；同样覆盖库条目的版本与内容变化。
    /// </summary>
    internal static List<string> DiffVersionJson(JsonObject current, JsonObject target)
    {
        var changes = new List<string>();
        var keys = new List<string>();
        foreach (var field in SyncFields)
            if (current.ContainsKey(field) || target.ContainsKey(field))
                keys.Add(field);

        var extra = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var pair in target)
            if (!keys.Contains(pair.Key))
                extra.Add(pair.Key);
        foreach (var pair in current)
            if (!keys.Contains(pair.Key))
                extra.Add(pair.Key);
        keys.AddRange(extra);

        foreach (var key in keys)
        {
            if (string.Equals(key, "libraries", StringComparison.Ordinal))
                _DiffLibraries(current, target, changes);
            else
                _DiffNode(key, current[key], target[key], changes);
        }

        return changes;
    }

    /// <summary>当前版本文件与备份的差异摘要，按展示上限截断。</summary>
    internal static List<string> DiffForRestore(JsonObject current, JsonObject backup)
    {
        return CapChanges(DiffVersionJson(current, backup));
    }

    /// <summary>差异条目超过展示上限时截断，并追加剩余数量。</summary>
    private static List<string> CapChanges(List<string> changes)
    {
        if (changes.Count <= MaxChangeLines)
            return changes;
        var extra = changes.Count - MaxChangeLines;
        var capped = changes.Take(MaxChangeLines).ToList();
        capped.Add($"… (+{extra})");
        return capped;
    }

    private static void _DiffNode(string prefix, JsonNode? local, JsonNode? target, List<string> changes)
    {
        var localObject = local as JsonObject;
        var targetObject = target as JsonObject;
        if ((local is null || localObject is not null)
            && (target is null || targetObject is not null)
            && (localObject is not null || targetObject is not null))
        {
            var keys = new List<string>();
            if (targetObject is not null)
                foreach (var pair in targetObject)
                    keys.Add(pair.Key);
            if (localObject is not null)
                foreach (var pair in localObject)
                    if (targetObject is null || !targetObject.ContainsKey(pair.Key))
                        keys.Add(pair.Key);

            foreach (var key in keys)
            {
                JsonNode? localValue = null;
                JsonNode? targetValue = null;
                localObject?.TryGetPropertyValue(key, out localValue);
                targetObject?.TryGetPropertyValue(key, out targetValue);
                _DiffNode($"{prefix}.{key}", localValue, targetValue, changes);
            }

            return;
        }

        if (JsonNode.DeepEquals(local, target))
            return;

        if (local is JsonArray || target is JsonArray)
        {
            changes.Add($"{prefix}  {DescribeArray(local, target)}");
            return;
        }

        changes.Add($"{prefix}  {FormatValue(prefix, local)} → {FormatValue(prefix, target)}");
    }

    private static string DescribeArray(JsonNode? local, JsonNode? target)
    {
        if (local is JsonArray localArray && target is JsonArray otherArray)
            return localArray.Count == otherArray.Count
                ? "(array content changed)"
                : $"(array {localArray.Count} → {otherArray.Count})";
        var localCount = local is JsonArray leftArray ? $"[{leftArray.Count}]" : "-";
        var targetCount = target is JsonArray rightArray ? $"[{rightArray.Count}]" : "-";
        return $"{localCount} → {targetCount}";
    }

    private static string FormatValue(string path, JsonNode? node)
    {
        if (node is null)
            return "-";
        if (node is not JsonValue)
            return node is JsonArray array ? $"[{array.Count}]" : "{object}";

        var text = node.ToString();
        if (path.EndsWith(".sha1", StringComparison.OrdinalIgnoreCase))
            return _ShortHash(text);
        return text.Length > 48 ? text[..45] + "…" : text;
    }

    /// <summary>
    /// 按 <c>group:artifact[:classifier]</c> 对比库条目：版本变化给出 <c>旧 → 新</c>，
    /// 版本相同但条目内容（sha1、url、rules、natives 等）变化单独标记，并保留新增与删除条目。
    /// </summary>
    private static void _DiffLibraries(JsonObject local, JsonObject official, List<string> changes)
    {
        var localEntries = _ParseLibraries(local);
        var officialEntries = _ParseLibraries(official);
        var used = new bool[localEntries.Count];

        // 同一 group:artifact 可能对应多个条目（例如 1.13.2 起不带 natives 与带 natives 的两个同版本条目），
        // 因此不能按 key 建字典覆盖，而是逐条配对：优先匹配内容完全一致的条目，其次匹配同 key 的未使用条目。
        foreach (var entry in officialEntries)
        {
            var index = -1;
            for (var i = 0; i < localEntries.Count; i++)
            {
                if (used[i]
                    || !string.Equals(localEntries[i].Key, entry.Key, StringComparison.OrdinalIgnoreCase)
                    || !JsonNode.DeepEquals(localEntries[i].Node, entry.Node))
                    continue;
                index = i;
                break;
            }

            if (index < 0)
                for (var i = 0; i < localEntries.Count; i++)
                {
                    if (used[i]
                        || !string.Equals(localEntries[i].Key, entry.Key, StringComparison.OrdinalIgnoreCase))
                        continue;
                    index = i;
                    break;
                }

            if (index < 0)
            {
                changes.Add($"libraries  + {entry.Name}");
                continue;
            }

            used[index] = true;
            var current = localEntries[index];

            if (!string.Equals(current.Version, entry.Version, StringComparison.Ordinal))
            {
                changes.Add($"libraries  {entry.Key}  {current.Version} → {entry.Version}");
                continue;
            }

            if (JsonNode.DeepEquals(current.Node, entry.Node))
                continue;

            var paths = new List<string>();
            _CollectChangedPaths(string.Empty, current.Node, entry.Node, paths);
            var detail = paths.Count == 0 ? "value" : string.Join(", ", paths.Take(3));
            if (paths.Count > 3)
                detail += $", +{paths.Count - 3}";
            changes.Add($"libraries  {entry.Key}  {entry.Version}  (entry changed: {detail})");
        }

        for (var i = 0; i < localEntries.Count; i++)
            if (!used[i])
                changes.Add($"libraries  - {localEntries[i].Name}");
    }

    private sealed record LibraryInfo(string Key, string Version, string Name, JsonObject Node);

    private static List<LibraryInfo> _ParseLibraries(JsonObject json)
    {
        var result = new List<LibraryInfo>();
        if (json["libraries"] is not JsonArray libraries)
            return result;

        foreach (var node in libraries)
        {
            if (node is not JsonObject library)
                continue;
            var name = library["name"]?.ToString();
            if (string.IsNullOrWhiteSpace(name))
                continue;
            var parts = name.Split(':');
            if (parts.Length < 3)
                continue;
            var key = parts.Length >= 4
                ? $"{parts[0]}:{parts[1]}:{parts[3]}"
                : $"{parts[0]}:{parts[1]}";
            result.Add(new LibraryInfo(key, parts[2], name, library));
        }

        return result;
    }

    private static void _CollectChangedPaths(
        string prefix,
        JsonNode? local,
        JsonNode? target,
        List<string> paths)
    {
        if (local is JsonObject localObject && target is JsonObject targetObject)
        {
            var keys = targetObject.Select(pair => pair.Key).ToList();
            foreach (var pair in localObject)
                if (!targetObject.ContainsKey(pair.Key))
                    keys.Add(pair.Key);
            foreach (var key in keys)
            {
                localObject.TryGetPropertyValue(key, out var localValue);
                targetObject.TryGetPropertyValue(key, out var targetValue);
                _CollectChangedPaths(
                    prefix.Length == 0 ? key : $"{prefix}.{key}",
                    localValue,
                    targetValue,
                    paths);
            }

            return;
        }

        if (JsonNode.DeepEquals(local, target))
            return;
        paths.Add(prefix.Length == 0 ? "value" : prefix);
    }

    /// <summary>以本地 JSON 为基底，只替换同步字段，其余内容（加载器、inheritsFrom、个人改动）保持原样。</summary>
    private static JsonObject _BuildUpdated(JsonObject local, JsonObject official)
    {
        var updated = (JsonObject)local.DeepClone();
        foreach (var key in SyncFields)
        {
            if (official[key] is { } node)
                updated[key] = node.DeepClone();
            else
                updated.Remove(key);
        }

        return updated;
    }

    private static string _ShortHash(string? hash) =>
        string.IsNullOrEmpty(hash) ? "-" : hash[..Math.Min(8, hash.Length)];
}
