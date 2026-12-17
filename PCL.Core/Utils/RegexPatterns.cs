using System.Text.RegularExpressions;

namespace PCL.Core.Utils;

/// <summary>
/// 基于代码生成优化的正则表达式实例。
/// </summary>
public static partial class RegexPatterns
{
    /// <summary>
    /// ISO 8601 当日终点时间写法 24:00(:00)(.0…)，语义等于次日零点。
    /// </summary>
    public static readonly Regex Iso8601EndOfDay = _Iso8601EndOfDay();
    [GeneratedRegex(@"[Tt]24:00(?::00(?:\.0+)?)?(?=[Zz+\-]|$)")]
    private static partial Regex _Iso8601EndOfDay();

    /// <summary>
    /// Semantic Versioning (SemVer) 规范的版本号，包含可选的 v 前缀。
    /// </summary>
    public static readonly Regex SemVer = _SemVer();
    private const string PatternSemVer =
        @"^v?(?<major>0|[1-9]\d*)\.(?<minor>0|[1-9]\d*)\.(?<patch>0|[1-9]\d*)" +
        @"(?:-(?<prerelease>(?:0|[1-9]\d*|\d*[a-zA-Z-][0-9a-zA-Z-]*)(?:\.(?:0|[1-9]\d*|\d*[a-zA-Z-][0-9a-zA-Z-]*))*))?" +
        @"(?:\+(?<build>[0-9a-zA-Z-]+(?:\.[0-9a-zA-Z-]+)*))?$";
    [GeneratedRegex(PatternSemVer, RegexOptions.ExplicitCapture)]
    private static partial Regex _SemVer();

    /// <summary>
    /// 简单匹配 HTTP(S) URI。
    /// </summary>
    public static readonly Regex HttpUri = _HttpUri();
    private const string PatternHttpUri = @"^https?://(?:\[[^\]\s]+\]|[^/\s?#:]+)(?::\d{1,5})?(?:/[^\s?#]*)?(?:\?[^\s#]*)?(?:#\S*)?$";
    [GeneratedRegex(PatternHttpUri, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex _HttpUri();
    /// <summary>
    /// LastPending(_Xxx).log 路径。
    /// </summary>
    public static readonly Regex LastPendingLogPath = _LastPendingLogPath();
    [GeneratedRegex(@"\\LastPending[_]?[^\\]*\.log$", RegexOptions.IgnoreCase)]
    private static partial Regex _LastPendingLogPath();

    /// <summary>
    /// Mod Loader 不兼容的错误提示。
    /// </summary>
    public static readonly Regex IncompatibleModLoaderErrorHint = _IncompatibleModLoaderErrorHint();
    [GeneratedRegex(@"(incompatible[\s\S]+'Fabric Loader' \(fabricloader\)|Mod ID: '(?:neo)?forge', Requested by '([^']+)')")]
    private static partial Regex _IncompatibleModLoaderErrorHint();
    /// <summary>
    /// 使用 IsMatch 检查是否存在中文字符
    /// </summary>
    public static readonly Regex HasChineseChar = _HasChineseChar();
    [GeneratedRegex("[\u4e00-\u9fbb]")]
    private static partial Regex _HasChineseChar();
    
    /// <summary>
    /// NTFS 8.3 文件名格式
    /// </summary>
    public static readonly Regex Ntfs83FileName = _Ntfs83FileName();
    [GeneratedRegex(@".{2,}~\d")]
    private static partial Regex _Ntfs83FileName();
    
    public static readonly Regex UncPath = _UncPath();
    [GeneratedRegex("""^\\\\[^\\/:*?"<>|]+\\[^\\/:*?"<>|]+(\\[^\\/:*?"<>|]+)*\\?$""")]
    private static partial Regex _UncPath();

    #region Minecraft 实例解析

    public static readonly Regex OptiFineVersion = _OptiFineVersion();
    [GeneratedRegex(@"(?<=HD_U_)[^"":/]+", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex _OptiFineVersion();

    /// <summary>
    /// 从 OptiFine 的 Maven 坐标（optifine:OptiFine:X.Y.Z_...）中提取 Minecraft 版本号。
    /// </summary>
    public static readonly Regex OptiFineMinecraftVersion = _OptiFineMinecraftVersion();
    [GeneratedRegex(@"(?<=optifine:OptiFine:)[0-9]{1,2}\.[0-9+.]+", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex _OptiFineMinecraftVersion();

    public static readonly Regex LegacyFabricVersion = _LegacyFabricVersion();
    [GeneratedRegex(@"(?<=(net.fabricmc:fabric-loader:))[0-9\.]+(\+build.[0-9]+)?", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex _LegacyFabricVersion();

    public static readonly Regex FabricVersion = _FabricVersion();
    [GeneratedRegex(@"(?<=(net.fabricmc:fabric-loader:))[0-9\.]+(\+build.[0-9]+)?", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex _FabricVersion();

    public static readonly Regex QuiltVersion = _QuiltVersion();
    [GeneratedRegex(@"(?<=(org.quiltmc:quilt-loader:))[0-9\.]+(\+build.[0-9]+)?((-beta.)[0-9]([0-9]?))", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex _QuiltVersion();

    public static readonly Regex CleanroomVersion = _CleanroomVersion();
    [GeneratedRegex(@"(?<=(com.cleanroommc:cleanroom:))[0-9\.]+(\+build.[0-9]+)?(-alpha)?", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex _CleanroomVersion();

    /// <summary>
    /// 匹配 Forge 主版本号（位于 "forge:X.Y.Z-" 之后）。
    /// </summary>
    public static readonly Regex ForgeMainVersion = _ForgeMainVersion();
    [GeneratedRegex(@"(?<=forge:[0-9\.]+(_pre[0-9]*)?\-)[0-9\.]+", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex _ForgeMainVersion();

    /// <summary>
    /// 从 Forge / fmlloader 的 Maven 坐标（net.minecraftforge:forge:X.Y.Z-...）中提取 Minecraft 版本号。
    /// </summary>
    public static readonly Regex ForgeMinecraftVersion = _ForgeMinecraftVersion();
    [GeneratedRegex(@"(?<=net\.minecraftforge:(?:forge|fmlloader):)[0-9]{1,2}\.[0-9+.]+", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex _ForgeMinecraftVersion();

    /// <summary>
    /// 匹配旧版 Forge Maven 坐标中的版本号（net.minecraftforge:minecraftforge:X.Y.Z）。
    /// </summary>
    public static readonly Regex ForgeLegacyLibVersion = _ForgeLegacyLibVersion();
    [GeneratedRegex(@"(?<=net\.minecraftforge:minecraftforge:)[0-9\.]+", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex _ForgeLegacyLibVersion();

    /// <summary>
    /// 匹配 fmlloader Maven 坐标中的 Forge 加载器版本号（net.minecraftforge:fmlloader:X.Y.Z-VERSION）。
    /// </summary>
    public static readonly Regex ForgeLibVersion = _ForgeLibVersion();
    [GeneratedRegex(@"(?<=net\.minecraftforge:fmlloader:[0-9\.]+-)[0-9\.]+", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex _ForgeLibVersion();

    public static readonly Regex FabricLikeLibVersion = _FabricLikeLibVersion();
    [GeneratedRegex(@"(?<=((fabricmc)|(quiltmc)|(legacyfabric)):intermediary:)[^""]*", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex _FabricLikeLibVersion();

    public static readonly Regex LabyModVersion = _LabyModVersion();
    [GeneratedRegex(@"(?<=-Dnet.labymod.running-version=)1.[0-9+.]+", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex _LabyModVersion();

    public static readonly Regex MinecraftJsonVersion = _MinecraftJsonVersion();
    [GeneratedRegex(@"(([1-9][0-9]w[0-9]{2}[a-g])|((1|[2-9][0-9])\.[0-9]+(\.[0-9]+)?(-(pre|rc|snapshot-?)[1-9]*| Pre-Release( [1-9])?)?))(_unobfuscated)?", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex _MinecraftJsonVersion();

    public static readonly Regex MinecraftDownloadUrlVersion = _MinecraftDownloadUrlVersion();
    [GeneratedRegex(@"(?<=launcher.mojang.com/mc/game/)[^/]*", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex _MinecraftDownloadUrlVersion();

    public static readonly Regex CatchLwjglInLib = _CatchLwjglInLib();
    [GeneratedRegex(@"(?<=org.lwjgl:)lwjgl(-[a-z._.\-.0-9]*)(?=(:[0-9].[0-9].[0-9](-[a-z.0-9._.\-]*)?:([a-z._.\-.0-9]*)?))", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex _CatchLwjglInLib();

    #endregion

    #region Minecraft 下载信息

    /// <summary>
    /// 匹配 NeoForge 版本列表 JSON 中的版本号
    /// </summary>
    public static readonly Regex DlNeoForgeVersion = _DlNeoForgeVersion();
    [GeneratedRegex(@"(?<="")(1\.20\.1-)?\d+\.[^\.]+\.\d+(\.\d+)?(-(beta|alpha)(\.\d+)?)?(\+snapshot-\d+)?(\+pre-\d+)?(?="")", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex _DlNeoForgeVersion();

    #endregion
    
    #region 外部组件

    public static readonly Regex ModIdMatch = _ModIdMatch();
    [GeneratedRegex(@"[0-9a-zA-Z_-]+", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex _ModIdMatch();
    #endregion
}
