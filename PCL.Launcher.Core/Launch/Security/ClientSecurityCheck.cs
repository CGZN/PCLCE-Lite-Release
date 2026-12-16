using PCL.Core.App;
using PCL.Core.App.Localization;

namespace PCL;

/// <summary>
/// 启动前的客户端安全检查。
/// 仅做检测与提示，任何情况下都不会中断启动流程。
/// <para>覆盖两类问题：Log4j2 远程代码执行（Log4Shell）与 Minecraft2Shell（lwjgl-freetype 字体越界写）。</para>
/// </summary>
public static class ClientSecurityCheck
{
    /// <summary>
    /// 执行安全检查。调用方应保证实例已通过基础校验并完成加载。
    /// </summary>
    public static void Run(McInstance instance)
    {
        try
        {
            _CheckLog4J(instance);
            _CheckFreeType(instance);
        }
        catch (Exception ex)
        {
            // 安全检查本身不应影响启动，出现任何异常都只记录日志
            LauncherCommon.Log(ex, "[Security] 客户端安全检查执行失败，已跳过", LauncherLogLevel.Debug);
        }
    }

    private static void _CheckLog4J(McInstance instance)
    {
        var vulnerable = Log4jSecurity.IsVulnerable(instance, out var declaredVersion);
        GameLaunch.McLaunchLog(
            $"[Security] Log4j2 版本：{declaredVersion ?? "未在库列表中声明"}，判定为{(vulnerable ? "存在风险" : "安全")}");
        if (!vulnerable)
            return;

        // 版本 JSON 声明的官方日志配置已落盘并通过校验时，参数装配阶段会直接使用它
        if (LoggingConfig.GetArgument(instance) is not null)
        {
            GameLaunch.McLaunchLog("[Security] 已使用版本 JSON 的官方日志配置，跳过提示");
            return;
        }

        // 官方配置尚未就绪（首次启动的下载阶段由加载器完成），但内置修补配置可用，装配参数时会注入兜底
        if (Log4jSecurity.GetMitigationConfigPath(instance) is not null)
        {
            GameLaunch.McLaunchLog("[Security] 已准备好内置 Log4j 修补配置，跳过提示");
            return;
        }

        if (States.Hint.LaunchLog4J)
            return;

        var choice = LaunchUi.ShowMessageBox(
            Lang.Text("Minecraft.Launch.Precheck.Log4J.Message", instance.Name),
            Lang.Text("Minecraft.Launch.Precheck.Log4J.Title"),
            Lang.Text("Common.Action.Confirm"),
            Lang.Text("Common.Hint.DoNotShowAgain"),
            isWarn: true);
        if (choice == 2)
            States.Hint.LaunchLog4J = true;
    }

    private static void _CheckFreeType(McInstance instance)
    {
        var libraries = Libraries.McLibListGet(instance, false);
        var declaredVersion = SecurityDetection.GetLibraryVersion(libraries, "org.lwjgl", "lwjgl-freetype");
        if (declaredVersion is null)
        {
            // 1.20.4 及更早不依赖 FreeType，无需提示
            if (instance.releaseTime >= SecurityDetection.FreeTypeRangeStart)
                GameLaunch.McLaunchLog("[Security] 未在库列表中找到 lwjgl-freetype");
            return;
        }

        // 库列表在返回前已应用原生库覆盖表：3.4.x 整体替换核心库，3.3.3 只替换原生库。
        // 只要任一 freetype 条目带 -mojang- 标记，说明 Mojang 修补版已生效，不能再按「有漏洞」提示。
        var patchedVersion = SecurityDetection.GetPatchedLibraryVersion(
            libraries,
            "org.lwjgl",
            "lwjgl-freetype");
        if (patchedVersion is not null)
        {
            var logVersion = declaredVersion.Contains("-mojang-", StringComparison.OrdinalIgnoreCase)
                ? declaredVersion
                : $"{declaredVersion} → {patchedVersion}";
            GameLaunch.McLaunchLog($"[Security] lwjgl-freetype 版本：{logVersion}，已应用 Mojang 修补版本");
            return;
        }

        if (!SecurityDetection.TryParseVersion(declaredVersion, out var version))
        {
            GameLaunch.McLaunchLog($"[Security] 无法解析 lwjgl-freetype 版本：{declaredVersion}");
            return;
        }

        var vulnerable = version < SecurityDetection.FreeTypeSafeVersion;
        GameLaunch.McLaunchLog(
            $"[Security] lwjgl-freetype 版本：{declaredVersion}，判定为{(vulnerable ? "存在风险" : "安全")}");
        if (!vulnerable || States.Hint.LaunchFreeType)
            return;

        var choice = LaunchUi.ShowMessageBox(
            Lang.Text("Minecraft.Launch.Precheck.FreeType.Message", instance.Name, declaredVersion),
            Lang.Text("Minecraft.Launch.Precheck.FreeType.Title"),
            Lang.Text("Common.Action.Confirm"),
            Lang.Text("Common.Hint.DoNotShowAgain"),
            isWarn: true);
        if (choice == 2)
            States.Hint.LaunchFreeType = true;
    }
}
