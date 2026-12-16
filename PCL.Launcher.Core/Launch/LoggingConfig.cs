using PCL.Core.App;
using PCL.Core.IO.Net.Http;
using PCL.Core.Utils;
using PCL.Network;

namespace PCL;

/// <summary>
/// 版本 JSON 中 <c>logging</c> 字段（官方日志配置）的解析、下载与参数生成。
/// <para>
/// 官方启动器会把 <c>logging.client.file</c> 下载到 <c>assets/log_configs</c>， 并把
/// <c>logging.client.argument</c>（形如 <c>-Dlog4j.configurationFile=${path}</c>）传给 JVM。 这也是 Mojang
/// 为 1.7.2–1.18 提供的 Log4Shell 修复通道。
/// </para>
/// </summary>
public static class LoggingConfig
{
    private const string AssetsFolderName = "assets";
    private const string ConfigFolderName = "log_configs";

    /// <summary>获取 <c>logging.client</c> 节点；未声明时返回空。</summary>
    public static JsonObject? GetClientConfig(McInstance instance)
    {
        return instance.JsonObject["logging"]?["client"] as JsonObject;
    }

    /// <summary>配置文件名，即 JSON 中的 <c>file.id</c>。</summary>
    public static string? GetFileName(McInstance instance)
    {
        var id = GetClientConfig(instance)?["file"]?["id"]?.ToString();
        return string.IsNullOrWhiteSpace(id) ? null : id;
    }

    /// <summary>配置文件的本地路径：<c>&lt;MC 文件夹&gt;/assets/log_configs/&lt;id&gt;</c>。</summary>
    public static string? GetLocalPath(McInstance instance)
    {
        var name = GetFileName(instance);
        var mcFolder = GameFolders.mcFolderSelected;
        if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(mcFolder))
            return null;
        return Path.Combine(mcFolder, AssetsFolderName, ConfigFolderName, name);
    }

    /// <summary>配置文件是否已存在且校验通过。</summary>
    public static bool IsReady(McInstance instance)
    {
        var path = GetLocalPath(instance);
        return path is not null && File.Exists(path) && _BuildChecker(instance).Check(path) is null;
    }

    /// <summary>构造下载项；已就绪或 JSON 缺少必要信息时返回空。</summary>
    public static DownloadFile? CreateDownloadFile(McInstance instance)
    {
        if (IsReady(instance))
            return null;

        var path = GetLocalPath(instance);
        var url = GetClientConfig(instance)?["file"]?["url"]?.ToString();
        if (path is null || string.IsNullOrWhiteSpace(url))
            return null;

        return new DownloadFile(
            GameDownload.DlSourceLauncherOrMetaGet(url),
            path,
            _BuildChecker(instance));
    }

    /// <summary>
    /// 已就绪时返回可直接使用的 JVM 参数（已替换 <c>${path}</c>），否则返回空。
    /// </summary>
    public static string? GetArgument(McInstance instance)
    {
        var argument = GetClientConfig(instance)?["argument"]?.ToString();
        var path = GetLocalPath(instance);
        if (string.IsNullOrWhiteSpace(argument) || path is null || !IsReady(instance))
            return null;

        return argument.Replace("${path}", $"\"{path}\"");
    }

    private static FileChecker _BuildChecker(McInstance instance)
    {
        var file = GetClientConfig(instance)?["file"];
        return new FileChecker(
            hash: file?["sha1"]?.ToString(),
            actualSize: file?["size"]?.ToObject<long>() ?? -1);
    }

    /// <summary>
    /// 确保官方日志配置已下载到本地。失败只记录日志并返回 <c>false</c>，不影响启动。
    /// <para>该文件很小（约 1 KB），单独同步下载即可；走下载器会在失败时中断整个启动流程。</para>
    /// </summary>
    public static bool TryEnsure(McInstance instance)
    {
        try
        {
            if (IsReady(instance))
                return true;

            var file = CreateDownloadFile(instance);
            if (file is null)
                return false;

            using var cancellation = new CancellationTokenSource(TimeSpan.FromSeconds(20));
            foreach (var url in file.Urls)
            {
                try
                {
                    using var response = HttpRequest.Create(url)
                        .SendAsync(retryTimes: 1, cancellationToken: cancellation.Token)
                        .GetAwaiter().GetResult();
                    response.EnsureSuccessStatusCode();
                    var bytes = response.Content.ReadAsByteArrayAsync(cancellation.Token)
                        .GetAwaiter().GetResult();

                    Directory.CreateDirectory(Path.GetDirectoryName(file.LocalPath)!);
                    File.WriteAllBytes(file.LocalPath, bytes);

                    if (IsReady(instance))
                        return true;
                    LauncherCommon.Log($"[Security] 日志配置校验未通过，尝试下一个源：{url}", LauncherLogLevel.Debug);
                }
                catch (Exception ex)
                {
                    LauncherCommon.Log(ex, $"[Security] 下载日志配置失败：{url}", LauncherLogLevel.Debug);
                }
            }

            return false;
        }
        catch (Exception ex)
        {
            // 构造下载项、解析 JSON 等环节同样可能失败，一并兜底，保证加载器不会因此失败
            LauncherCommon.Log(ex, "[Security] 获取日志配置失败，已跳过", LauncherLogLevel.Debug);
            return false;
        }
    }
}
