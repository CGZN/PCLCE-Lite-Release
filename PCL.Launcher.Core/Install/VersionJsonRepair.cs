using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using PCL.Core.App.Localization;
using PCL.Core.IO;
using PCL.Core.Utils;
using PCL.Text;

namespace PCL;

/// <summary>版本文件检查与修复的状态。</summary>
public enum VersionJsonRepairState
{
    /// <summary>版本文件正常，无需写入。</summary>
    Healthy,

    /// <summary>存在可以自动修复的问题，已生成修复后的 JSON。</summary>
    Repairable,

    /// <summary>存在无法离线修复的问题，需要重新安装或手动处理。</summary>
    Unrepairable
}

/// <summary>版本文件检查与修复的结果。</summary>
public sealed class VersionJsonRepairResult
{
    public required VersionJsonRepairState State { get; init; }

    /// <summary>实例名称。</summary>
    public string InstanceName { get; init; } = "";

    /// <summary>被检查的版本文件路径。</summary>
    public string JsonPath { get; init; } = "";

    /// <summary>已执行的修复条目，可直接展示或写入日志。</summary>
    public IReadOnlyList<string> Changes { get; init; } = [];

    /// <summary>无法自动修复、但不阻止继续补全文件的提示。</summary>
    public IReadOnlyList<string> Warnings { get; init; } = [];

    /// <summary>修复后的完整 JSON；只有 <see cref="VersionJsonRepairState.Repairable" /> 时非空。</summary>
    public JsonObject? RepairedJson { get; init; }

    /// <summary>无法修复时的原因描述。</summary>
    public string? Reason { get; init; }
}

/// <summary>
/// 实例版本文件的离线检查与确定性修复。
/// <para>
/// 只做可预期、可回滚的修改：语法损坏时尝试恢复最近的 <c>.pclbak</c> 有效备份；移除自引用的
/// <c>inheritsFrom</c>；补全缺失的 <c>id</c>；对合并后的实例 JSON（无 <c>inheritsFrom</c>）从本地原版
/// 版本文件补全缺失的 <c>releaseTime</c>、<c>time</c>、<c>type</c>、<c>assetIndex</c>、<c>downloads</c>、
/// <c>logging</c>。不会改动 <c>assets</c>、加载器库条目、<c>mainClass</c>、启动参数，也不会转换 HMCL
/// <c>patches</c> 格式。写入前会通过 <see cref="VersionFileBackupStore" /> 生成 <see cref="VersionFileBackupKind.Repair" />
/// 备份。
/// </para>
/// </summary>
public static class VersionJsonRepair
{
    private static readonly string[] DateFields = ["releaseTime", "time"];
    private static readonly string[] SimpleFields = ["type"];
    private static readonly string[] VanillaOnlyFields = ["assetIndex", "downloads", "logging"];

    /// <summary>检查实例的版本文件，不写入磁盘。</summary>
    public static VersionJsonRepairResult Inspect(McInstance instance)
    {
        try
        {
            var jsonPath = _ResolveJsonPath(instance);
            if (jsonPath is null)
                return new VersionJsonRepairResult
                {
                    State = VersionJsonRepairState.Unrepairable,
                    InstanceName = instance.Name,
                    Reason = Lang.Text("Instance.Overall.Repair.Json.Missing")
                };

            if (!Files.TryReadAllText(jsonPath, out var text, out var readError))
            {
                LauncherCommon.Log(
                    readError!,
                    $"读取实例 {instance.Name} 的版本文件失败",
                    LauncherLogLevel.Debug);
                return new VersionJsonRepairResult
                {
                    State = VersionJsonRepairState.Unrepairable,
                    InstanceName = instance.Name,
                    JsonPath = jsonPath,
                    Reason = Lang.Text(
                        "Instance.Overall.Repair.Json.Reason.ReadFailed",
                        readError?.Message ?? string.Empty)
                };
            }

            return InspectText(text, instance.Name, jsonPath);
        }
        catch (Exception ex)
        {
            LauncherCommon.Log(ex, $"检查实例 {instance.Name} 的版本文件失败");
            return new VersionJsonRepairResult
            {
                State = VersionJsonRepairState.Unrepairable,
                InstanceName = instance.Name,
                Reason = ex.Message
            };
        }
    }

    /// <summary>检查给定文本对应的版本文件，不写入磁盘（纯函数，供单元测试使用）。</summary>
    internal static VersionJsonRepairResult InspectText(string text, string instanceName, string jsonPath)
    {
        JsonObject? root = null;
        try
        {
            if (!string.IsNullOrWhiteSpace(text))
                root = JsonCompat.ParseNode(text) as JsonObject;
        }
        catch
        {
            root = null;
        }

        var changes = new List<string>();
        var warnings = new List<string>();

        if (root is null)
        {
            var backup = _FindLatestValidBackup(jsonPath, out var backupJson);
            if (backup is null || backupJson is null)
                return new VersionJsonRepairResult
                {
                    State = VersionJsonRepairState.Unrepairable,
                    InstanceName = instanceName,
                    JsonPath = jsonPath,
                    Reason = Lang.Text("Instance.Overall.Repair.Json.SyntaxErrorNoBackup")
                };

            changes.Add(Lang.Text(
                "Instance.Overall.Repair.Json.Change.RestoredBackup",
                Path.GetFileName(backup.Path)));
            var repairedBackup = _InspectObject(
                backupJson,
                instanceName,
                jsonPath,
                changes,
                warnings,
                out var blockingReason);
            // 备份本身结构不完整时仍然恢复，把无法修复的问题降级为提示
            if (blockingReason is not null)
                warnings.Add(blockingReason);

            return new VersionJsonRepairResult
            {
                State = VersionJsonRepairState.Repairable,
                InstanceName = instanceName,
                JsonPath = jsonPath,
                Changes = changes,
                Warnings = warnings,
                RepairedJson = repairedBackup
            };
        }

        var updated = _InspectObject(root, instanceName, jsonPath, changes, warnings, out var blocking);
        if (blocking is not null)
            return new VersionJsonRepairResult
            {
                State = VersionJsonRepairState.Unrepairable,
                InstanceName = instanceName,
                JsonPath = jsonPath,
                Warnings = warnings,
                Reason = blocking
            };

        if (changes.Count == 0)
            return new VersionJsonRepairResult
            {
                State = VersionJsonRepairState.Healthy,
                InstanceName = instanceName,
                JsonPath = jsonPath,
                Warnings = warnings
            };

        return new VersionJsonRepairResult
        {
            State = VersionJsonRepairState.Repairable,
            InstanceName = instanceName,
            JsonPath = jsonPath,
            Changes = changes,
            Warnings = warnings,
            RepairedJson = updated
        };
    }

    /// <summary>
    /// 写入修复后的版本文件。写入前在版本目录的 <c>.pclbak</c> 子目录生成 <see cref="VersionFileBackupKind.Repair" />
    /// 备份；采用先写临时文件再替换的方式，使用无 BOM 的 UTF-8。成功返回 <c>null</c>，失败返回错误描述。
    /// </summary>
    public static string? Apply(VersionJsonRepairResult result)
    {
        if (result.State != VersionJsonRepairState.Repairable
            || result.RepairedJson is null
            || string.IsNullOrWhiteSpace(result.JsonPath))
            return Lang.Text("Instance.Overall.Repair.Json.Reason.NothingToApply");

        var tempPath = result.JsonPath + ".tmp";
        try
        {
            var backupPath = VersionFileBackupStore.Create(
                result.JsonPath,
                VersionFileBackupKind.Repair)?.Path;

            Files.WriteAllText(tempPath, result.RepairedJson.ToString(), new UTF8Encoding(false));
            File.Move(tempPath, result.JsonPath, true);
            LauncherCommon.Log(
                $"[Version] 已修复实例版本文件：{result.JsonPath}（{string.Join("；", result.Changes)}；备份：{backupPath ?? "无"}）");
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

            LauncherCommon.Log(ex, "修复实例版本文件失败：" + result.JsonPath);
            return ex.Message;
        }
    }

    private static JsonObject _InspectObject(
        JsonObject source,
        string instanceName,
        string jsonPath,
        List<string> changes,
        List<string> warnings,
        out string? blockingReason)
    {
        blockingReason = null;
        var repaired = (JsonObject)source.DeepClone();

        // 自引用继承（继承目标就是自己）会让继承链解析出现歧义，直接移除。
        // 既比较实例文件夹名，也比较 JSON 自身的 id，避免导入后改名的实例漏判。
        if (repaired["inheritsFrom"] is JsonValue inheritValue)
        {
            var inheritTarget = inheritValue.ToString();
            var selfId = repaired["id"]?.ToString();
            var isSelfReference =
                string.Equals(inheritTarget, instanceName, StringComparison.OrdinalIgnoreCase)
                || (!string.IsNullOrWhiteSpace(selfId)
                    && string.Equals(inheritTarget, selfId, StringComparison.OrdinalIgnoreCase));
            if (isSelfReference)
            {
                repaired.Remove("inheritsFrom");
                changes.Add(Lang.Text("Instance.Overall.Repair.Json.Change.RemoveSelfInherit"));
            }
        }

        if (string.IsNullOrWhiteSpace(repaired["id"]?.ToString()))
        {
            repaired["id"] = instanceName;
            changes.Add(Lang.Text("Instance.Overall.Repair.Json.Change.FillId"));
        }

        // HMCL patches 格式只在内存中合并，磁盘格式不做转换
        var isHmcl = repaired.ContainsKey("patches") && !repaired.ContainsKey("time");
        if (isHmcl)
            return repaired;

        var inheritName = repaired["inheritsFrom"]?.ToString();
        var isMerged = string.IsNullOrWhiteSpace(inheritName);

        if (!isMerged)
        {
            // 带 inheritsFrom 的 JSON 允许省略原版字段，只检查父版本是否存在
            var versionDir = Path.GetDirectoryName(jsonPath);
            var versionsDir = string.IsNullOrEmpty(versionDir) ? null : Path.GetDirectoryName(versionDir);
            if (!string.IsNullOrEmpty(versionsDir))
            {
                var parentPath = Path.Combine(versionsDir, inheritName!, inheritName! + ".json");
                if (!File.Exists(parentPath))
                    warnings.Add(Lang.Text(
                        "Instance.Overall.Repair.Json.Warning.ParentMissing",
                        inheritName!));
            }

            return repaired;
        }

        // 合并后的实例 JSON 应自带完整原版字段；缺失时从本地原版版本文件补全，只补缺不覆盖
        var vanillaJson = _TryLoadVanillaRoot(repaired, instanceName, jsonPath);
        var missingFields = new List<string>();

        foreach (var field in DateFields)
            if (_IsInvalidDate(repaired[field]))
            {
                if (vanillaJson?[field] is { } value)
                {
                    repaired[field] = value.DeepClone();
                    changes.Add(Lang.Text("Instance.Overall.Repair.Json.Change.FillField", field));
                }
                else if (vanillaJson is null)
                {
                    missingFields.Add(field);
                }
            }

        foreach (var field in SimpleFields)
            if (string.IsNullOrWhiteSpace(repaired[field]?.ToString()))
            {
                if (vanillaJson?[field] is { } value)
                {
                    repaired[field] = value.DeepClone();
                    changes.Add(Lang.Text("Instance.Overall.Repair.Json.Change.FillField", field));
                }
                else if (vanillaJson is null)
                {
                    missingFields.Add(field);
                }
            }

        foreach (var field in VanillaOnlyFields)
            if (repaired[field] is null)
            {
                if (vanillaJson?[field] is { } value)
                {
                    repaired[field] = value.DeepClone();
                    changes.Add(Lang.Text("Instance.Overall.Repair.Json.Change.FillField", field));
                }
                else if (vanillaJson is null)
                {
                    missingFields.Add(field);
                }
            }

        if (missingFields.Count > 0)
            warnings.Add(Lang.Text(
                "Instance.Overall.Repair.Json.Warning.MissingFields",
                string.Join(", ", missingFields)));

        if (repaired["libraries"] is not JsonArray)
            warnings.Add(Lang.Text("Instance.Overall.Repair.Json.Warning.MissingLibraries"));

        if (string.IsNullOrWhiteSpace(repaired["mainClass"]?.ToString()))
            blockingReason = Lang.Text("Instance.Overall.Repair.Json.Reason.NoMainClass");

        return repaired;
    }

    private static bool _IsInvalidDate(JsonNode? node)
    {
        if (node is null)
            return true;
        var text = node.ToString();
        return string.IsNullOrWhiteSpace(text) || !JsonCompat.TryParseDateTime(text, out _);
    }

    private static JsonObject? _TryLoadVanillaRoot(
        JsonObject instanceJson,
        string instanceName,
        string jsonPath)
    {
        var versionDir = Path.GetDirectoryName(jsonPath);
        var versionsDir = string.IsNullOrEmpty(versionDir) ? null : Path.GetDirectoryName(versionDir);
        if (string.IsNullOrEmpty(versionsDir))
            return null;

        foreach (var candidate in _GetVanillaCandidates(instanceJson, instanceName))
        {
            if (string.Equals(candidate, instanceName, StringComparison.OrdinalIgnoreCase))
                continue;
            if (candidate.Contains('/') || candidate.Contains('\\')
                || candidate is "." or "..")
                continue;

            var path = Path.Combine(versionsDir, candidate, candidate + ".json");
            if (!File.Exists(path))
                continue;
            try
            {
                if (JsonCompat.ParseNode(Files.ReadAllTextOrEmpty(path)) is not JsonObject root)
                    continue;
                if (!_IsVanillaRoot(root, candidate))
                {
                    LauncherCommon.Log(
                        $"跳过非原版候选版本文件：{path}",
                        LauncherLogLevel.Debug);
                    continue;
                }

                return root;
            }
            catch (Exception ex)
            {
                LauncherCommon.Log(ex, $"读取原版版本文件失败：{path}", LauncherLogLevel.Debug);
            }
        }

        return null;
    }

    /// <summary>
    ///     判断候选文件是否为原版版本文件：不继承其他版本、不含 HMCL patches，且 id 与候选版本号一致。
    ///     用于避免从其他加载器实例或错误版本号的文件复制字段。
    /// </summary>
    private static bool _IsVanillaRoot(JsonObject root, string candidate)
    {
        if (!string.IsNullOrWhiteSpace(root["inheritsFrom"]?.ToString()))
            return false;
        if (root["patches"] is JsonArray)
            return false;
        var id = root["id"]?.ToString();
        return string.Equals(id?.Trim(), candidate.Trim(), StringComparison.OrdinalIgnoreCase);
    }

    private static IEnumerable<string> _GetVanillaCandidates(JsonObject json, string instanceName)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        IEnumerable<string?> Raw()
        {
            yield return json["clientVersion"]?.ToString();

            if (json["patches"] is JsonArray patches)
                foreach (var patch in patches.OfType<JsonObject>())
                    if (patch["id"]?.ToString() == "game")
                        yield return patch["version"]?.ToString();

            if (json["arguments"]?["game"] is JsonArray gameArguments)
                for (var i = 0; i + 1 < gameArguments.Count; i++)
                    if (gameArguments[i]?.ToString() == "--fml.mcVersion")
                        yield return gameArguments[i + 1]?.ToString();

            var inherit = json["inheritsFrom"]?.ToString();
            if (!string.IsNullOrWhiteSpace(inherit)
                && !string.Equals(inherit, instanceName, StringComparison.OrdinalIgnoreCase))
                yield return inherit;

            var libraries = json["libraries"]?.ToString() ?? "";
            yield return libraries.RegexSeek(RegexPatterns.ForgeMinecraftVersion);
            yield return libraries.RegexSeek(RegexPatterns.OptiFineMinecraftVersion);
            yield return libraries.RegexSeek(RegexPatterns.FabricLikeLibVersion);

            yield return (json["id"]?.ToString() ?? "")
                .RegexSeek(RegexPatterns.MinecraftJsonVersion, RegexOptions.IgnoreCase);
            yield return instanceName.RegexSeek(
                RegexPatterns.MinecraftJsonVersion,
                RegexOptions.IgnoreCase);
        }

        foreach (var candidate in Raw())
            if (!string.IsNullOrWhiteSpace(candidate) && seen.Add(candidate))
                yield return candidate!;
    }

    private static VersionFileBackup? _FindLatestValidBackup(string jsonPath, out JsonObject? json)
    {
        json = null;
        foreach (var backup in VersionFileBackupStore.List(jsonPath))
        {
            try
            {
                var text = File.ReadAllText(backup.Path, Encoding.UTF8);
                if (JsonCompat.ParseNode(text) is not JsonObject root)
                    continue;
                json = root;
                return backup;
            }
            catch
            {
                // 备份损坏时继续尝试更旧的备份
            }
        }

        return null;
    }

    private static string? _ResolveJsonPath(McInstance instance)
    {
        var folder = instance.PathInstance;
        if (!Directory.Exists(folder))
            return null;

        var jsonPath = Path.Combine(folder, $"{instance.Name}.json");
        if (File.Exists(jsonPath))
            return jsonPath;

        // 与 McInstance.JsonText 保持一致：文件夹下只有一个 JSON 时将其作为实例 JSON
        var jsonFiles = Directory.GetFiles(folder, "*.json");
        return jsonFiles.Length == 1 ? jsonFiles[0] : null;
    }
}
