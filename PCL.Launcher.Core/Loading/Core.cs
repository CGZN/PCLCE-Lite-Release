using PCL.Core.App.Localization;

namespace PCL;

public static partial class Loading
{
    public enum LoaderFolderRunType
    {
        RunOnUpdated,
        ForceRun,
        UpdateOnly
    }

    public static SafeList<LoaderBase> loaderTaskbar = new();
    public static double loaderTaskbarProgress;

    private static TaskbarProgressState _loaderTaskbarProgressLast =
        TaskbarProgressState.None;

    private static readonly Dictionary<LoaderBase, LoaderFolderDictionaryEntry>
        LoaderFolderDictionary = new();

    public static void LoaderTaskbarAdd<T>(LoaderCombo<T> loader)
    {
        LoadingUi.Current?.TaskAdded(loader);
        loaderTaskbar.Add(loader);
        LauncherCommon.Log($"[Taskbar] {loader.name} 已加入任务列表");
    }

    public static void LoaderTaskbarProgressRefresh()
    {
        try
        {
            TaskbarProgressState newState;
            var newProgress = LoaderTaskbarProgressGet();
            foreach (var task in loaderTaskbar.ToList())
                if (loaderTaskbar.All(l => l.State != LoadState.Loading)
                    || task.State == LoadState.Waiting
                    || task.State == LoadState.Aborted)
                {
                    LoadingUi.Current?.TaskRefreshed(task);
                    loaderTaskbar.Remove(task);
                    LauncherCommon.Log($"[Taskbar] {task.name} 已移出任务列表");
                }

            if (newProgress <= 0d || newProgress >= 1d || loaderTaskbarProgress > newProgress)
                loaderTaskbarProgress = newProgress;
            else
                loaderTaskbarProgress = loaderTaskbarProgress * 0.9d + newProgress * 0.1d;
            LoadingUi.Current?.UpdateButtonProgress(loaderTaskbarProgress);
            if (loaderTaskbar.Count == 0 || loaderTaskbarProgress == 1d)
                newState = TaskbarProgressState.None;
            else if (loaderTaskbarProgress < 0.015d)
                newState = TaskbarProgressState.Indeterminate;
            else
                newState = TaskbarProgressState.Normal;

            if (_loaderTaskbarProgressLast == newState) return;

            _loaderTaskbarProgressLast = newState;
            LoadingUi.Current?.UpdateTaskbar(newState, loaderTaskbarProgress);
        }
        catch (Exception ex)
        {
            LauncherCommon.Log(
                ex,
                "刷新任务栏进度显示失败",
                LauncherLogLevel.Feedback,
                userSummary: Lang.Text("Application.Loader.Error.OperationFailed"));
        }
    }

    public static double LoaderTaskbarProgressGet()
    {
        try
        {
            return loaderTaskbar.Count == 0
                ? 1d
                : Math.Clamp(
                    loaderTaskbar.Select(l => l.Progress).Average(),
                    0,
                    1
                );
        }
        catch (Exception ex)
        {
            LauncherCommon.Log(
                ex,
                "获取任务栏进度出错",
                LauncherLogLevel.Feedback,
                userSummary: Lang.Text("Application.Loader.Error.OperationFailed"));
            return 0.5d;
        }
    }

    /// <summary>
    ///     执行以文件夹检测作为输入的加载器。加载器需以文件夹路径为输入值。
    ///     返回是否执行了加载器。
    /// </summary>
    /// <param name="extraPath">用于检查文件夹修改的额外路径。该路径不会传入加载器。</param>
    /// <param name="loaderInput">如果不想要文件夹路径为输入值，则传入期望数据</param>
    public static bool LoaderFolderRun(
        LoaderBase loader,
        string folderPath,
        LoaderFolderRunType type,
        int maxDepth = 0,
        string extraPath = "",
        bool waitForExit = false,
        object? loaderInput = null)
    {
        if (!_LoaderFolderShouldRun(loader, folderPath, type, maxDepth, extraPath))
            return false;

        if (waitForExit)
            loader.WaitForExit(loaderInput ?? folderPath, isForceRestart: true);
        else
            loader.Start(loaderInput ?? folderPath, true);
        return true;
    }

    /// <summary>
    ///     <see cref="LoaderFolderRun" /> 的异步版本，以 <see cref="LoaderBase.WaitForExitAsync" /> 代替
    ///     <see cref="LoaderBase.WaitForExit" /> 等待加载器结束，因此不会阻塞调用线程。
    ///     <para>
    ///         在 UI 线程中等待加载器结果时必须使用本方法。加载器结束前会在工作线程上触发
    ///         <see cref="LoaderBase.PreviewFinish" />，其中的页面初始化逻辑需要回到 UI 线程执行；
    ///         若 UI 线程此时正阻塞在同步等待中，两者会互相等待形成死锁，界面永久卡死。
    ///     </para>
    ///     加载器执行失败时只记录日志，不向上抛出，由调用方按“未获得结果”处理。
    /// </summary>
    /// <param name="extraPath">用于检查文件夹修改的额外路径。该路径不会传入加载器。</param>
    /// <param name="loaderInput">如果不想要文件夹路径为输入值，则传入期望数据</param>
    /// <returns>是否执行了加载器。</returns>
    public static async Task<bool> LoaderFolderRunAsync(
        LoaderBase loader,
        string folderPath,
        LoaderFolderRunType type,
        int maxDepth = 0,
        string extraPath = "",
        object? loaderInput = null)
    {
        if (!_LoaderFolderShouldRun(loader, folderPath, type, maxDepth, extraPath))
            return false;

        try
        {
            await loader.WaitForExitAsync(loaderInput ?? folderPath, isForceRestart: true)
                .ConfigureAwait(true);
        }
        catch (Exception ex)
        {
            LauncherCommon.Log(
                ex,
                $"文件夹加载器执行失败（{loader.name}）",
                LauncherLogLevel.Developer);
        }

        return true;
    }

    /// <summary>
    ///     按文件夹修改时间判断加载器是否需要执行，并把本次检查结果写入缓存。
    ///     返回 <see langword="false" /> 表示本次不应执行加载器。
    /// </summary>
    private static bool _LoaderFolderShouldRun(
        LoaderBase loader,
        string folderPath,
        LoaderFolderRunType type,
        int maxDepth,
        string extraPath)
    {
        var value = new LoaderFolderDictionaryEntry
        {
            folderPath = folderPath + extraPath,
            lastCheckTime = null
        };
        try
        {
            var folderInfo = new DirectoryInfo(folderPath + extraPath);
            value.lastCheckTime = folderInfo.Exists
                ? GetActualLastWriteTimeUtc(folderInfo, maxDepth)
                : null;
            if (type == LoaderFolderRunType.RunOnUpdated
                && LoaderFolderDictionary.ContainsKey(loader))
            {
                if (folderInfo.Exists)
                {
                    if (LoaderFolderDictionary[loader].lastCheckTime is not null
                        && value.Equals(LoaderFolderDictionary[loader]))
                        return false;
                }
                else if (LoaderFolderDictionary[loader].lastCheckTime is null)
                {
                    return false;
                }
            }
        }
        catch (Exception ex)
        {
            LauncherCommon.Log(ex, "文件夹加载器启动检测出错");
        }

        LoaderFolderDictionary[loader] = value;
        return type != LoaderFolderRunType.UpdateOnly;
    }

    private static DateTime GetActualLastWriteTimeUtc(DirectoryInfo folderInfo, int maxDepth)
    {
        var time = folderInfo.LastWriteTimeUtc;
        if (maxDepth <= 0) return time;
        foreach (var folder in folderInfo.EnumerateDirectories())
        {
            var folderTime = GetActualLastWriteTimeUtc(folder, maxDepth - 1);
            if (folderTime > time)
                time = folderTime;
        }

        return time;
    }
}