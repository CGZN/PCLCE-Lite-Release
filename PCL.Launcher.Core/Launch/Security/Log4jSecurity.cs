using PCL.Core.App;
using PCL.Core.Minecraft.Launch.Utils;

namespace PCL;

/// <summary>
/// 旧版本 Log4j2 漏洞的检测与内置缓解配置。
/// <para>
/// 1.7.2–1.16.5 使用的 Log4j 低于 2.10，<c>-Dlog4j2.formatMsgNoLookups</c> 对这些版本无效，
/// 只能通过 <c>-Dlog4j.configurationFile</c> 指定与官方一致的修补配置来缓解 Log4Shell。
/// 版本 JSON 声明了 <c>logging</c> 字段时优先使用官方配置（见 <see cref="LoggingConfig" />），
/// 本类只负责官方配置不可用时的内置兜底。
/// </para>
/// </summary>
public static class Log4jSecurity
{
    /// <summary>13w39a / 1.7.2 起改用 Log4j2；此前的版本不受 Log4Shell 影响。</summary>
    private static readonly DateTime VulnerableRangeStart = new(2013, 9, 26);

    /// <summary>1.17-pre1 起使用 Log4j 2.14，启动参数即可缓解，不再需要配置文件。</summary>
    private static readonly DateTime VulnerableRangeEnd = new(2021, 6, 8);

    /// <summary>
    /// 17w15a（2017-04-12）起控制台布局由 <c>XMLLayout</c> 改为 <c>LegacyXMLLayout</c>， 因此 1.12 与 1.7–1.11.2
    /// 必须使用不同的修补配置，否则会因找不到布局类而崩溃。
    /// </summary>
    private static readonly DateTime LegacyLayoutBoundary = new(2017, 4, 12);

    /// <summary>Log4j 2.10.0 起才支持 formatMsgNoLookups。</summary>
    private static readonly Version SafeVersion = new(2, 10);

    /// <summary>
    /// 判断实例是否处于 <c>-Dlog4j2.formatMsgNoLookups</c> 无效的版本区间。 优先使用库列表中声明的 log4j-core 版本，
    /// 未声明时退回版本发布时间判断。
    /// </summary>
    public static bool IsVulnerable(McInstance instance, out string? declaredVersion)
    {
        declaredVersion = SecurityDetection.GetLibraryVersion(instance, "org.apache.logging.log4j", "log4j-core");
        return IsVulnerable(declaredVersion, instance.releaseTime);
    }

    /// <summary>
    /// 依据已声明的 log4j-core 版本与版本发布时间判断是否处于受影响区间。
    /// 声明了可解析的版本时以声明为准，否则按发布时间落在 Log4j2 且低于 2.10 的区间（13w39a 至 1.17-pre1 前）判断。
    /// </summary>
    internal static bool IsVulnerable(string? declaredVersion, DateTime releaseTime)
    {
        if (SecurityDetection.TryParseVersion(declaredVersion, out var version))
            return version < SafeVersion;

        return releaseTime >= VulnerableRangeStart
               && releaseTime < VulnerableRangeEnd;
    }

    /// <summary>
    /// 是否可以对实例注入缓解配置。用户关闭开关、启用了调试级 log4j 配置、或实例自带
    /// <c>log4j2.xml</c> 时一律不注入，以免覆盖使用者的配置。
    /// <para>实例开关与调试配置开关都按 <c>instance.PathInstance</c> 读取，与实例设置页写入的键一致；调试配置的判定必须与 <c>_AddDebugLog4jConfigJvmArgs</c> 使用同一个键，否则会出现两边都判定为“不需要 / 不能用”而漏掉防护。</para>
    /// </summary>
    public static bool CanMitigate(McInstance instance)
    {
        if (!IsVulnerable(instance, out _))
            return false;
        return CanMitigate(
            true,
            Config.Launch.DisableLegacyLog4jFix,
            Config.Instance.DisableLegacyLog4jFix[instance.PathInstance],
            Config.Instance.UseDebugLof4j2Config[instance.PathInstance],
            _HasOwnLoggingConfig(instance));
    }

    /// <summary>
    /// 纯判定：只有版本受影响、全局与实例开关均未关闭修复、未启用调试配置且实例没有自带
    /// <c>log4j2.xml</c> 时才允许注入内置配置。
    /// </summary>
    internal static bool CanMitigate(
        bool vulnerable,
        bool globalDisabled,
        bool instanceDisabled,
        bool useDebugConfig,
        bool hasOwnLoggingConfig)
    {
        return vulnerable
               && !globalDisabled
               && !instanceDisabled
               && !useDebugConfig
               && !hasOwnLoggingConfig;
    }

    /// <summary>17w15a 之前（1.7–1.11.2）需要 XMLLayout 版配置，之后使用 LegacyXMLLayout 版。</summary>
    internal static bool NeedsLegacyLayoutConfig(DateTime releaseTime)
    {
        return releaseTime < LegacyLayoutBoundary;
    }

    /// <summary>
    /// 释放并返回内置修补配置的路径；无法或无需缓解时返回空。调用方需先确认版本 JSON 没有官方配置。
    /// </summary>
    public static string? GetMitigationConfigPath(McInstance instance)
    {
        if (!CanMitigate(instance))
            return null;

        try
        {
            return NeedsLegacyLayoutConfig(instance.releaseTime)
                ? LaunchEnvUtils.ExtractLegacyFixLog4j2Config()
                : LaunchEnvUtils.ExtractFixLog4j2Config();
        }
        catch (Exception ex)
        {
            LauncherCommon.Log(ex, "[Security] 释放 Log4j 修补配置失败", LauncherLogLevel.Debug);
            return null;
        }
    }

    /// <summary>实例目录内是否有自带（例如模组或整合包附带）的 log4j 配置。</summary>
    private static bool _HasOwnLoggingConfig(McInstance instance)
    {
        try
        {
            var path = instance.PathIndie;
            return !string.IsNullOrWhiteSpace(path) && File.Exists(Path.Combine(path, "log4j2.xml"));
        }
        catch
        {
            return false;
        }
    }
}
