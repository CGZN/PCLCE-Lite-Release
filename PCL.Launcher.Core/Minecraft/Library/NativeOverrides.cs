using PCL.Core.App;

namespace PCL;

public static partial class Libraries
{
    private const string NativeOverrideResourcePath = "Resources/lwjgl-native-overrides.json";

    private static readonly Lazy<NativeOverrideTable> NativeOverrides =
        new(_LoadNativeOverrides);

    private static void _ApplyNativeLibraryOverrides(List<McLibToken> tokens, string customMcFolder)
    {
        var librariesRoot = Path.Combine(customMcFolder, "libraries");
        var vulnerable = new List<McLibToken>();
        foreach (var token in tokens)
        {
            if (token.IsLocal || !_TryGetOverride(token, out var name, out var sha1, out var size))
                continue;
            if (tokens.Any(other => !ReferenceEquals(other, token) && other.OriginalName == name))
            {
                vulnerable.Add(token);
                continue;
            }

            var parts = name.Split(':');
            var classifier = parts.Length > 3 ? $"-{parts[3]}" : "";
            var localPath = McLibGet(
                $"{parts[0]}:{parts[1]}:{parts[2]}",
                customMcFolder: customMcFolder);
            localPath = localPath[..^4] + classifier + ".jar";

            var originalName = token.OriginalName;
            token.OriginalName = name;
            token.LocalPath = localPath;
            token.Url = "https://libraries.minecraft.net/"
                        + Path.GetRelativePath(librariesRoot, localPath)
                            .Replace(Path.DirectorySeparatorChar, '/');
            token.Sha1 = sha1;
            token.size = size;
            LauncherCommon.Log($"[Minecraft] 已将原生库 {originalName} 替换为 {name}");
        }

        tokens.RemoveAll(vulnerable.Contains);
    }

    private static bool _TryGetOverride(McLibToken token, out string name, out string? sha1, out long size)
    {
        name = "";
        sha1 = null;
        size = 0L;

        if (NativeOverrides.Value.Replacements.TryGetValue(token.OriginalName, out var entry))
        {
            if (token.IsNatives && entry["name"]!.GetValue<string>().Split(':').Length < 4)
            {
                var parts = token.OriginalName.Split(':');
                var prefix = $"{parts[1]}-{parts[2]}-";
                var file = Path.GetFileNameWithoutExtension(token.LocalPath);
                if (!file.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
                    || !NativeOverrides.Value.Replacements.TryGetValue(
                        $"{token.OriginalName}:{file[prefix.Length..]}", out entry))
                    return false;
            }

            name = entry["name"]!.GetValue<string>();
            sha1 = entry["sha1"]?.GetValue<string>();
            size = entry["size"]?.GetValue<long>() ?? 0L;
            return true;
        }

        return _TryGetDynamicFreeTypeOverride(token, out name, out sha1, out size);
    }

    /// <summary>
    /// 按 <c>lwjgl-freetype</c> 条目自身版本动态判定修补目标（对齐 pcl-aurora）：
    /// 任意 3.3.x / 3.4.x 原生库与旧 <c>-mojang</c>（不含 2.15.0）构建统一收敛到 2.15.0 构建；
    /// 已含 2.15.0 的构建保持不变；核心 Java 库只升级同版本的旧 <c>-mojang</c> 构建，不跨版本替换绑定。
    /// </summary>
    private static bool _TryGetDynamicFreeTypeOverride(
        McLibToken token,
        out string name,
        out string? sha1,
        out long size)
    {
        name = "";
        sha1 = null;
        size = 0L;

        var parts = token.OriginalName.Split(':');
        if (parts.Length < 3
            || !parts[0].Equals("org.lwjgl", StringComparison.OrdinalIgnoreCase)
            || !parts[1].Equals("lwjgl-freetype", StringComparison.OrdinalIgnoreCase))
            return false;

        var version = parts[2];
        if (string.IsNullOrEmpty(version))
            return false;

        string? classifier = null;
        if (parts.Length > 3)
        {
            classifier = parts[3];
        }
        else if (token.IsNatives)
        {
            // 旧版版本 JSON 的 natives 条目 Name 不含 classifier，需从本地文件名反推
            var prefix = $"{parts[1]}-{version}-";
            var file = Path.GetFileNameWithoutExtension(token.LocalPath);
            if (!file.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                return false;
            classifier = file[prefix.Length..];
        }

        if (classifier is null)
        {
            var coreTarget = _ResolveFreeTypeCoreVersion(version);
            if (coreTarget is null)
                return false;
            name = $"org.lwjgl:lwjgl-freetype:{coreTarget}";
        }
        else
        {
            if (!classifier.StartsWith("natives-", StringComparison.Ordinal))
                return false;
            if (classifier.Equals("natives-macos-patch", StringComparison.Ordinal))
                classifier = "natives-macos";

            var targetVersion = _ResolveFreeTypeNativeVersion(version, classifier);
            if (targetVersion is null)
                return false;
            name = $"org.lwjgl:lwjgl-freetype:{targetVersion}:{classifier}";
        }

        if (string.Equals(name, token.OriginalName, StringComparison.Ordinal))
            return false;
        if (!NativeOverrides.Value.Targets.TryGetValue(name, out var artifact))
            return false;

        sha1 = artifact.Sha1;
        size = artifact.Size;
        return true;
    }

    /// <summary>
    /// 计算原生库应使用的修补版本号；无需或无法替换时返回 <c>null</c>。
    /// 3.3.x / 3.4.x 统一使用 <c>3.4.3-mojang-2.15.0</c>（与覆盖表 3.3.3 的既有映射一致），
    /// 3.4.1 系列保持 <c>3.4.1-mojang-2.15.0.3</c>；3.4.3 系列没有 Windows x86 包，回退到 <c>3.4.1-mojang-2.15.0.3</c>。
    /// </summary>
    private static string? _ResolveFreeTypeNativeVersion(string version, string classifier)
    {
        string targetVersion;
        if (version.Contains("-mojang", StringComparison.OrdinalIgnoreCase)
            && version.Contains("2.15.0", StringComparison.Ordinal))
        {
            // 已包含 FreeType 2.15.0 修复，仅按 classifier 校验是否有对应原生包
            targetVersion = version;
        }
        else
        {
            var dashIndex = version.IndexOf('-');
            var numeric = dashIndex >= 0 ? version[..dashIndex] : version;
            if (numeric.Equals("3.4.1", StringComparison.Ordinal)
                || numeric.StartsWith("3.4.1.", StringComparison.Ordinal))
                targetVersion = "3.4.1-mojang-2.15.0.3";
            else if (numeric.StartsWith("3.3.", StringComparison.Ordinal)
                     || numeric.StartsWith("3.4.", StringComparison.Ordinal))
                targetVersion = "3.4.3-mojang-2.15.0";
            else
                return null;
        }

        if (!_HasFreeTypeArtifact(targetVersion, classifier)
            && classifier.Equals("natives-windows-x86", StringComparison.Ordinal))
            targetVersion = "3.4.1-mojang-2.15.0.3";
        return _HasFreeTypeArtifact(targetVersion, classifier) ? targetVersion : null;
    }

    /// <summary>核心 Java 库只把同版本的旧 <c>-mojang</c> 构建升级到 2.15.0 构建；其余保持原样。</summary>
    private static string? _ResolveFreeTypeCoreVersion(string version)
    {
        if (!version.Contains("-mojang", StringComparison.OrdinalIgnoreCase)
            || version.Contains("2.15.0", StringComparison.Ordinal))
            return null;
        if (version.StartsWith("3.4.3-", StringComparison.Ordinal))
            return "3.4.3-mojang-2.15.0";
        if (version.StartsWith("3.4.1-", StringComparison.Ordinal))
            return "3.4.1-mojang-2.15.0.3";
        return null;
    }

    private static bool _HasFreeTypeArtifact(string version, string classifier)
    {
        return NativeOverrides.Value.Targets.ContainsKey(
            $"org.lwjgl:lwjgl-freetype:{version}:{classifier}");
    }

    private static NativeOverrideTable _LoadNativeOverrides()
    {
        var result = new NativeOverrideTable();
        try
        {
            using var stream = Basics.GetResourceStream(NativeOverrideResourcePath);
            if (stream is null || JsonNode.Parse(stream)?["replacements"] is not JsonObject table)
                return result;

            foreach (var (name, value) in table)
            {
                if (value is not JsonObject entry || entry["name"] is null)
                    continue;
                result.Replacements[name] = entry;
                var targetName = entry["name"]!.GetValue<string>();
                if (!string.IsNullOrEmpty(targetName))
                    result.Targets[targetName] = new OverrideArtifact(
                        entry["sha1"]?.GetValue<string>(),
                        entry["size"]?.GetValue<long>() ?? 0L);
            }
        }
        catch (Exception ex)
        {
            LauncherCommon.Log(ex, "[Minecraft] 读取原生库覆盖表失败");
        }

        return result;
    }

    private sealed class NativeOverrideTable
    {
        /// <summary>精确覆盖表：原坐标 → 覆盖条目。</summary>
        public Dictionary<string, JsonObject> Replacements { get; } = new(StringComparer.Ordinal);

        /// <summary>目标坐标 → 官方产物信息（sha1 / size），供动态判定复用。</summary>
        public Dictionary<string, OverrideArtifact> Targets { get; } = new(StringComparer.OrdinalIgnoreCase);
    }

    private readonly record struct OverrideArtifact(string? Sha1, long Size);
}
