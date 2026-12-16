using System.Diagnostics;
using PCL.Core.App;
using PCL.Core.App.Localization;
using PCL.Core.Minecraft.Profile;
using PCL.Core.Minecraft.Profile.Models;
using PCL.Core.Utils;

namespace PCL;

public static partial class GameLaunch
{
    public const string MesaLoaderWindowsVersion = "26.0.4";

    public const string LaunchStageLoginId = "Launch:Login";
    public const string LaunchStageGetJavaId = "Launch:GetJava";
    public const string LaunchStageLoggingConfigId = "Launch:LoggingConfig";
    public const string LaunchStageCompleteFilesId = "Launch:CompleteFiles";
    public const string LaunchStageGetArgumentsId = "Launch:GetArguments";
    public const string LaunchStageExtractNativesId = "Launch:ExtractNatives";
    public const string LaunchStagePreLaunchId = "Launch:PreLaunch";
    public const string LaunchStageCustomCommandId = "Launch:CustomCommand";
    public const string LaunchStageStartProcessId = "Launch:StartProcess";
    public const string LaunchStageWaitWindowId = "Launch:WaitWindow";
    public const string LaunchStageEndId = "Launch:End";
    public const string LaunchStageRootId = "Launch:Root";

    private static void McLaunchPrecheck()
    {
        if (Config.Debug.AddRandomDelay)
            Thread.Sleep(RandomUtils.NextInt(100, 2000));

        _ValidateLaunchPath();
        _ValidateLaunchInstance();

        // 安全检查只提示、不拦截，任何异常都不应影响启动
        ClientSecurityCheck.Run(InstanceList.McMcInstanceSelected!);

#if BETA
        _ShowDonateHint();
#endif

#if !DEBUG && !DEBUGCI
        _ShowPurchaseHint();
#endif
    }

    private static void _ValidateLaunchPath()
    {
        var instance = InstanceList.McMcInstanceSelected;
        if (instance is null)
            return;

        if (instance.PathIndie.Contains('!') || instance.PathIndie.Contains(';'))
            throw new Exception(
                Lang.Text("Minecraft.Launch.Precheck.InvalidPathChars", instance.PathIndie));
        if (instance.PathInstance.Contains('!') || instance.PathInstance.Contains(';'))
            throw new Exception(
                Lang.Text("Minecraft.Launch.Precheck.InvalidPathChars", instance.PathInstance));

        if (!LauncherCommon.IsUtf8CodePage()
            || States.Hint.NonAsciiGamePath
            || instance.PathInstance.IsAscii())
            return;

        var userChoice = LaunchUi.ShowMessageBox(
            Lang.Text("Minecraft.Launch.Precheck.NonAsciiPath.Message", instance.Name),
            Lang.Text("Minecraft.Launch.Precheck.NonAsciiPath.Title"),
            Lang.Text("Minecraft.Launch.Precheck.NonAsciiPath.Continue"),
            Lang.Text("Minecraft.Launch.Precheck.NonAsciiPath.Back"),
            Lang.Text("Common.Hint.DoNotShowAgain"));
        States.Hint.NonAsciiGamePath = userChoice switch
        {
            2 => throw new Exception("$$"),
            3 => true,
            _ => States.Hint.NonAsciiGamePath
        };
    }

    private static void _ValidateLaunchInstance()
    {
        var instance = InstanceList.McMcInstanceSelected;
        if (instance is null)
            throw new Exception(Lang.Text("Minecraft.Launch.Precheck.NoInstance"));

        instance.Load();
        if (instance.state == McInstanceState.Error)
            throw new Exception(
                Lang.Text("Minecraft.Launch.Precheck.InstanceError", instance.Desc));

        _ValidateLaunchProfile();
    }

    private static void _ValidateLaunchProfile()
    {
        var checkResult = "";
        LauncherCommon.RunInUiWait(() => checkResult = LoginProfile.IsProfileValid());
        var selectedProfile = ProfileService.Current;

        if (selectedProfile is null)
            checkResult = Lang.Text("Minecraft.Launch.Precheck.NoProfile");
        // 实例的「登录要求」（含 LabyMod 强制正版）不再作为启动拦截条件：
        // 任意类型的档案（含离线、第三方验证）都可以直接启动游戏。

        if (!string.IsNullOrEmpty(checkResult))
            throw new ArgumentException(checkResult);
    }

#if BETA
    private static readonly HashSet<int> DonateHintLaunchCounts =
    [
        10,
        20,
        40,
        60,
        80,
        100,
        120,
        150,
        200,
        250,
        300,
        350,
        400,
        500,
        600,
        700,
        800,
        900,
        1000,
        1200,
        1400,
        1600,
        1800,
        2000,
    ];

    private static void _ShowDonateHint()
    {
        if (currentLaunchOptions?.SaveBatch is not null)
            return;

        LauncherCommon.RunInNewThread(
            () =>
            {
                if (!DonateHintLaunchCounts.Contains(States.System.LaunchCount))
                    return;

                if (LaunchUi.ShowMessageBox(
                        Lang.Text("Minecraft.Launch.Donate.Message", States.System.LaunchCount),
                        Lang.Text("Minecraft.Launch.Donate.Title", States.System.LaunchCount),
                        Lang.Text("Minecraft.Launch.Donate.Support"),
                        Lang.Text("Minecraft.Launch.Donate.Decline")
                    ) == 1)
                {
                    LauncherUi.Interaction?.OpenWebsite("https://afdian.com/a/LTCat");
                }
            },
            "Donate");
    }
#endif

    /// <summary>
    ///     正版购买劝导。固定按中国大陆环境的情况处理，不再判定系统时区与区域设置，始终使用较温和的两按钮提示。
    /// </summary>
    private static void _ShowPurchaseHint()
    {
        if (ProfileService.HasMicrosoftProfile)
            return;

        if (LaunchUi.ShowMessageBox(
                Lang.Text("Minecraft.Launch.PurchaseHint.Message"),
                Lang.Text("Minecraft.Launch.PurchaseHint.Title"),
                Lang.Text("Minecraft.Launch.PurchaseHint.Purchase"),
                Lang.Text("Minecraft.Launch.PurchaseHint.Later")
            )
            == 1)
            LauncherUi.Interaction?.OpenWebsite(
                "https://www.xbox.com/zh-cn/games/store/minecraft-java-bedrock-edition-for-pc/9nxp44l49shj");
    }

    public static bool isLaunching;
    public static McLaunchOptions? currentLaunchOptions;

    public class McLaunchOptions
    {
        /// <summary>
        ///     额外的启动参数。
        /// </summary>
        public readonly List<string> ExtraArgs = [];

        /// <summary>
        ///     是否为 “测试游戏” 按钮启动的游戏。
        ///     如果是，则显示游戏实时日志。
        /// </summary>
        public bool IsTest = false;

        /// <summary>
        ///     将启动脚本保存到该地址，然后取消启动。这同时会改变启动时的提示等。
        ///     默认值：Nothing。不保存。
        /// </summary>
        public string? SaveBatch = null;

        /// <summary>
        ///     强制指定在启动后进入的服务器 IP。
        ///     默认值：Nothing。使用实例设置的值。
        /// </summary>
        public string? ServerIp = null;

        /// <summary>
        ///     指定在启动之后进入的存档名称。
        ///     默认值：Nothing。使用实例设置的值。
        /// </summary>
        public string? WorldName = null;

        /// <summary>
        ///     强行指定启动的 MC 实例。
        ///     默认值：Nothing。使用 McInstanceCurrent。
        /// </summary>
        public McInstance? instance = null;
    }

    /// <summary>
    ///     尝试启动 Minecraft。必须在 UI 线程调用。
    ///     返回是否实际开始了启动（如果没有，则一定弹出了错误提示）。
    /// </summary>
    public static bool McLaunchStart(McLaunchOptions? options = null)
    {
        isLaunching = true;
        currentLaunchOptions = options ?? new McLaunchOptions();
        if (!LauncherCommon.RunInUi())
            throw new Exception("McLaunchStart 必须在 UI 线程调用！");
        if (mcLaunchLoader.State == LoadState.Loading)
        {
            LauncherUi.Interaction?.ShowHint(
                Lang.Text("Minecraft.Launch.Error.AlreadyLaunching"),
                NotificationType.Error);
            isLaunching = false;
            return false;
        }

        if (!_TrySwitchLaunchInstance())
            return false;

        LaunchUi.PrepareLaunchNavigation();
        mcLaunchLoader.Start(options, true);
        return true;
    }

    private static bool _TrySwitchLaunchInstance()
    {
        if (currentLaunchOptions!.instance is null
            || InstanceList.McMcInstanceSelected == currentLaunchOptions.instance)
            return true;

        McLaunchLog($"在启动前切换到实例 {currentLaunchOptions.instance.Name}");
        currentLaunchOptions.instance.Load();
        if (currentLaunchOptions.instance.state == McInstanceState.Error)
        {
            LauncherUi.Interaction?.ShowHint(
                Lang.Text(
                    "Minecraft.Launch.Error.CannotLaunch",
                    currentLaunchOptions.instance.Desc
                ),
                NotificationType.Error);
            isLaunching = false;
            return false;
        }

        InstanceList.McMcInstanceSelected = currentLaunchOptions.instance;
        States.Game.SelectedInstance = InstanceList.McMcInstanceSelected.Name;
        LaunchUi.RefreshLaunchButtons();
        LaunchUi.RefreshLaunchPage(false);
        return true;
    }

    /// <summary>
    ///     记录启动日志。
    /// </summary>
    public static void McLaunchLog(string text)
    {
        text = LogFilter.FilterUserName(LogFilter.FilterAccessToken(text, '*'), '*');
        LaunchUi.AppendLaunchLog($"\r\n[{TimeUtils.GetTimeNow()}] {text}");
        LauncherCommon.Log($"[Launch] {text}");
    }

    public static Loading.LoaderTask<McLaunchOptions, object> mcLaunchLoader = new(
        "Loader Launch",
        McLaunchStart)
    {
        OnStateChanged = a => McLaunchState((dynamic)a)
    };

    public static Loading.LoaderCombo<object> mcLaunchLoaderReal = null!;
    public static Process? mcLaunchProcess;
    public static GameWatcher.Watcher? mcLaunchWatcher;

    private static void McLaunchState(Loading.LoaderTask<McLaunchOptions, object> loader)
    {
        switch (mcLaunchLoader.State)
        {
            case LoadState.Finished:
            case LoadState.Failed:
            case LoadState.Waiting:
            case LoadState.Aborted:
                LaunchUi.ShowLoginPage();
                break;

            case LoadState.Loading:
                LaunchUi.ClearLaunchLog();
                break;
        }
    }

    /// <summary>
    ///     指定启动中断时的提示文本。若不为 Nothing 则会显示为绿色。
    /// </summary>
    private static string? _abortHint;

    private static void McLaunchStart(Loading.LoaderTask<McLaunchOptions, object> loader)
    {
        LaunchUi.ShowLaunchingPage();
        _RunLaunchPrecheck();

        try
        {
            // 该开关用于在启动时跳过补全缺失的实例文件（原由区域限制触发，现改为调试开关）。
            var skipClientDownloads = Config.Debug.SkipClientDownload;
            if (skipClientDownloads
                && !GameDownload.McClientFilesAvailableLocally(InstanceList.McMcInstanceSelected!))
                LauncherCommon.Log(
                    "[Launch] 已跳过缺失文件补全，实例文件不完整时游戏可能无法正常启动");

            var launchLoader = _CreateLaunchLoader(skipClientDownloads);
            if (mcLoginLoader.State == LoadState.Finished)
                mcLoginLoader.State = LoadState.Waiting;
            mcLaunchLoaderReal = launchLoader;
            _abortHint = null;
            launchLoader.Start();
            Loading.LoaderTaskbarAdd(launchLoader);
            _WaitForLaunchLoader(launchLoader);
            _HandleLaunchResult(launchLoader);

            isLaunching = false;
        }
        catch (Exception ex)
        {
            _LogLaunchFailure(ex);
            throw;
        }
    }

    private static void _RunLaunchPrecheck()
    {
        try
        {
            McLaunchPrecheck();
            McLaunchLog("预检测已通过");
        }
        catch (Exception ex)
        {
            if (!ex.Message.StartsWithF("$$"))
                LauncherUi.Interaction?.ShowHint(
                    Lang.Text("Minecraft.Launch.Precheck.Failed.WithDetail", ex.Message),
                    NotificationType.Error);
            throw;
        }
    }

    private static Loading.LoaderCombo<object> _CreateLaunchLoader(bool skipClientDownloads)
    {
        var loaders = new List<Loading.LoaderBase>();
        loaders.AddRange(_CreateGameFileLoaders(skipClientDownloads));
        loaders.AddRange(_CreateProcessLoaders());

        return new Loading.LoaderCombo<object>(Lang.Text("Minecraft.Launch.Stage.Root"), loaders)
        {
            show = false,
            Identifier = LaunchStageRootId,
            DisplayNameFactory = () => Lang.Text("Minecraft.Launch.Stage.Root")
        };
    }

    private static List<Loading.LoaderBase> _CreateGameFileLoaders(bool skipClientDownloads)
    {
        var loaders = new List<Loading.LoaderBase>
        {
            new Loading.LoaderTask<int, int>(
                Lang.Text("Minecraft.Launch.Stage.GetJava"),
                McLaunchJava)
            {
                ProgressWeight = 4d,
                block = false,
                Identifier = LaunchStageGetJavaId,
                DisplayNameFactory = () => Lang.Text("Minecraft.Launch.Stage.GetJava")
            },
            mcLoginLoader
        };

        // 官方日志配置需在装配启动参数前就绪，否则无法把配置路径传给 JVM
        if (!skipClientDownloads)
        {
            var loggingLoader = _CreateLoggingConfigLoader();
            if (loggingLoader is not null)
                loaders.Add(loggingLoader);
        }

        loaders.Add(
            new Loading.LoaderCombo<string>(
                Lang.Text("Minecraft.Launch.Stage.CompleteFiles"),
                skipClientDownloads
                    ? []
                    : GameDownload.DlClientFix(
                        InstanceList.McMcInstanceSelected!,
                        false,
                        GameDownload.AssetsIndexExistsBehaviour.DownloadInBackground))
            {
                ProgressWeight = 15d,
                show = false,
                Identifier = LaunchStageCompleteFilesId,
                DisplayNameFactory = () => Lang.Text("Minecraft.Launch.Stage.CompleteFiles")
            });
        loaders.Add(
            new Loading.LoaderTask<string, List<Libraries.McLibToken>>(
                Lang.Text("Minecraft.Launch.Stage.GetArguments"),
                McLaunchArgumentMain)
            {
                ProgressWeight = 2d,
                Identifier = LaunchStageGetArgumentsId,
                DisplayNameFactory = () => Lang.Text("Minecraft.Launch.Stage.GetArguments")
            });

        return loaders;
    }

    /// <summary>
    /// 版本 JSON 声明了 <c>logging.client</c> 且本地缺失时，启动前确保官方日志配置就绪。
    /// 该加载器必须阻塞后续任务，否则装配参数时配置尚未落盘；下载失败只记录日志，不中断启动。
    /// </summary>
    private static Loading.LoaderBase? _CreateLoggingConfigLoader()
    {
        var instance = InstanceList.McMcInstanceSelected!;
        if (LoggingConfig.GetClientConfig(instance) is null || LoggingConfig.IsReady(instance))
            return null;

        return new Loading.LoaderTask<string, string>(
            Lang.Text("Minecraft.Launch.Stage.LoggingConfig"),
            task =>
            {
                LoggingConfig.TryEnsure(instance);
                task.output = "";
            })
        {
            ProgressWeight = 1d,
            show = false,
            Identifier = LaunchStageLoggingConfigId,
            DisplayNameFactory = () => Lang.Text("Minecraft.Launch.Stage.LoggingConfig")
        };
    }

    private static List<Loading.LoaderBase> _CreateProcessLoaders()
    {
        return
        [
            new Loading.LoaderTask<List<Libraries.McLibToken>, int>(
                Lang.Text("Minecraft.Launch.Stage.ExtractNatives"),
                McLaunchNatives)
            {
                ProgressWeight = 2d,
                Identifier = LaunchStageExtractNativesId,
                DisplayNameFactory = () => Lang.Text("Minecraft.Launch.Stage.ExtractNatives")
            },
            new Loading.LoaderTask<int, int>(
                Lang.Text("Minecraft.Launch.Stage.PreLaunch"),
                _ => McLaunchPrerun())
            {
                ProgressWeight = 1d,
                Identifier = LaunchStagePreLaunchId,
                DisplayNameFactory = () => Lang.Text("Minecraft.Launch.Stage.PreLaunch")
            },
            new Loading.LoaderTask<int, int>(
                Lang.Text("Minecraft.Launch.Stage.CustomCommand"),
                McLaunchCustom)
            {
                ProgressWeight = 1d,
                Identifier = LaunchStageCustomCommandId,
                DisplayNameFactory = () => Lang.Text("Minecraft.Launch.Stage.CustomCommand")
            },
            new Loading.LoaderTask<int, Process>(
                Lang.Text("Minecraft.Launch.Stage.StartProcess"),
                McLaunchRun)
            {
                ProgressWeight = 2d,
                Identifier = LaunchStageStartProcessId,
                DisplayNameFactory = () => Lang.Text("Minecraft.Launch.Stage.StartProcess")
            },
            new Loading.LoaderTask<Process, int>(
                Lang.Text("Minecraft.Launch.Stage.WaitWindow"),
                McLaunchWait)
            {
                ProgressWeight = 1d,
                Identifier = LaunchStageWaitWindowId,
                DisplayNameFactory = () => Lang.Text("Minecraft.Launch.Stage.WaitWindow")
            },
            new Loading.LoaderTask<int, int>(
                Lang.Text("Minecraft.Launch.Stage.End"),
                _ => McLaunchEnd())
            {
                ProgressWeight = 1d,
                Identifier = LaunchStageEndId,
                DisplayNameFactory = () => Lang.Text("Minecraft.Launch.Stage.End")
            }
        ];
    }

    private static void _WaitForLaunchLoader(Loading.LoaderCombo<object> launchLoader)
    {
        while (launchLoader.State == LoadState.Loading)
        {
            LaunchUi.RefreshLaunching();
            Thread.Sleep(100);
        }

        LaunchUi.RefreshLaunching();
    }

    private static void _HandleLaunchResult(Loading.LoaderCombo<object> launchLoader)
    {
        switch (launchLoader.State)
        {
            case LoadState.Finished:
                LauncherUi.Interaction?.ShowHint(
                    Lang.Text("Minecraft.Launch.Success", InstanceList.McMcInstanceSelected!.Name),
                    NotificationType.Success);
                break;

            case LoadState.Aborted:
                if (_abortHint is null)
                    LauncherUi.Interaction?.ShowHint(
                        currentLaunchOptions?.SaveBatch is null
                            ? Lang.Text("Minecraft.Launch.Cancelled")
                            : Lang.Text("Minecraft.Launch.ExportScript.Cancelled"));
                else
                    LauncherUi.Interaction?.ShowHint(_abortHint, NotificationType.Success);
                break;

            case LoadState.Failed:
                throw launchLoader.Error;

            case LoadState.Waiting:
            case LoadState.Loading:
            default:
                throw new Exception(
                    Lang.Text(
                        "Minecraft.Launch.Error.InvalidState",
                        LauncherCommon.GetStringFromEnum(launchLoader.State)));
        }
    }

    private static void _LogLaunchFailure(Exception ex)
    {
        var currentEx = ex;
        while (currentEx is not null)
        {
            if (currentEx.Message.StartsWithF("$"))
            {
                if (currentEx.Message != "$$")
                    LaunchUi.ShowMessageBox(
                        Lang.Text(
                            "Minecraft.Launch.Error.SpecialMessage.WithDetail",
                            currentEx.Message.TrimStart('$')
                        ),
                        currentLaunchOptions?.SaveBatch is null
                            ? Lang.Text("Launch.Error.Title")
                            : Lang.Text("Launch.Error.ExportScriptTitle"));
                return;
            }

            if (currentEx.InnerException is null)
                break;

            currentEx = currentEx.InnerException;
        }

        McLaunchLog($"错误：{ex}");
        LauncherCommon.Log(
            ex,
            currentLaunchOptions?.SaveBatch is null
                ? "Minecraft launch failed"
                : "Export script failed",
            LauncherLogLevel.Msgbox,
            currentLaunchOptions?.SaveBatch is null
                ? Lang.Text("Launch.Error.Title")
                : Lang.Text("Launch.Error.ExportScriptTitle"),
            currentLaunchOptions?.SaveBatch is null
                ? Lang.Text("Minecraft.Launch.Error.LaunchFailed")
                : Lang.Text("Minecraft.Launch.Error.ExportScriptFailed"));
    }
}