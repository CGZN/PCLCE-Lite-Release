namespace PCL;

/// <summary>
/// 安全检查共用的版本探测工具。
/// </summary>
internal static class SecurityDetection
{
    /// <summary>1.20.5（24w03a）起改用 FreeType 渲染资源包字体；此前使用 stb_truetype，不受 Minecraft2Shell 影响。</summary>
    internal static readonly DateTime FreeTypeRangeStart = new(2024, 4, 23);

    /// <summary>3.4.x（Mojang 分支）起包含 FreeType 修复。</summary>
    internal static readonly Version FreeTypeSafeVersion = new(3, 4);

    /// <summary>从实例的库列表中读取指定坐标的版本号；未声明则返回空。</summary>
    internal static string? GetLibraryVersion(McInstance instance, string group, string artifact)
    {
        return GetLibraryVersion(Libraries.McLibListGet(instance, false), group, artifact);
    }

    /// <summary>从库列表中读取指定坐标的首个声明版本号；未声明则返回空。</summary>
    internal static string? GetLibraryVersion(
        IEnumerable<Libraries.McLibToken> libraries,
        string group,
        string artifact)
    {
        foreach (var library in libraries)
            if (_TryParseCoordinate(library.OriginalName, group, artifact, out var version))
                return version;
        return null;
    }

    /// <summary>
    /// 从实例的库列表中读取带 <c>-mojang-</c> 标记的修补版本号；没有则返回空。
    /// 3.4.x 整体替换核心库，3.3.3 只替换原生库，因此不能只看首个条目的版本。
    /// </summary>
    internal static string? GetPatchedLibraryVersion(McInstance instance, string group, string artifact)
    {
        return GetPatchedLibraryVersion(Libraries.McLibListGet(instance, false), group, artifact);
    }

    /// <summary>从库列表中读取带 <c>-mojang-</c> 标记的修补版本号；没有则返回空。</summary>
    internal static string? GetPatchedLibraryVersion(
        IEnumerable<Libraries.McLibToken> libraries,
        string group,
        string artifact)
    {
        foreach (var library in libraries)
            if (_TryParseCoordinate(library.OriginalName, group, artifact, out var version)
                && version.Contains("-mojang-", StringComparison.OrdinalIgnoreCase))
                return version;
        return null;
    }

    private static bool _TryParseCoordinate(string? name, string group, string artifact, out string version)
    {
        version = "";
        if (string.IsNullOrWhiteSpace(name))
            return false;
        var parts = name.Split(':');
        if (parts.Length < 3)
            return false;
        if (!parts[0].Equals(group, StringComparison.OrdinalIgnoreCase)
            || !parts[1].Equals(artifact, StringComparison.OrdinalIgnoreCase))
            return false;
        version = parts[2];
        return true;
    }

    /// <summary>
    /// 解析形如 <c>3.4.3-mojang-2.15.0</c>、<c>2.8.1</c> 的版本号，忽略后缀。
    /// </summary>
    internal static bool TryParseVersion(string? raw, out Version version)
    {
        version = new Version(0, 0);
        if (string.IsNullOrWhiteSpace(raw))
            return false;

        var numbers = new List<int>();
        foreach (var part in raw.Split('-')[0].Split('.'))
        {
            if (!int.TryParse(part, out var value))
                break;
            numbers.Add(value);
        }

        if (numbers.Count == 0)
            return false;
        while (numbers.Count < 3)
            numbers.Add(0);

        version = new Version(numbers[0], numbers[1], numbers[2]);
        return true;
    }
}
