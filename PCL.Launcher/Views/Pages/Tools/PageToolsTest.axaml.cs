using System.Globalization;
using PCL.Core.App;
using PCL.Core.App.Localization;
using PCL.Core.IO;
using PCL.Core.Logging;
using PCL.Core.Platform;
using PCL.Core.UI;
using PCL.Core.UI.Dialogs;
using PCL.Core.UI.Hints;
using PCL.Core.Utils.Secret;
using PCL.Network;
using PCL.UI;
using PCL.UI.Controls;

namespace PCL.Views.Pages.Tools;

/// <summary>
/// 测试工具页：常用工具（清理垃圾、今日人品、启动次数、创建快捷方式、手动崩溃）。
/// </summary>
public partial class PageToolsTest : MyPageRight
{
    public PageToolsTest()
    {
        InitializeComponent();
        PanScroll = PanBack;
        Current = this;
        DataContext = ViewModel;
    }

    public static PageToolsTest? Current { get; private set; }

    public PageToolsTestViewModel ViewModel { get; } = new();

    /// <summary>WPF <c>PageToolsTest.RubbishClear</c> 的等价实现：运行中游戏、下载任务、清理确认、 完整清理范围与重启行为都与原版一致。</summary>
    public static void ClearTrash()
    {
        LauncherCommon.RunInUi(() =>
        {
            if (Current is { } page)
                page.ViewModel.CleanEnabled = false;
        });

        LauncherCommon.RunInNewThread(
            async () =>
            {
                try
                {
                    if (GameWatcher.hasRunningMinecraft
                        || GameLaunch.mcLaunchLoader.State == LoadState.Loading)
                    {
                        HintService.Show(Hints.Info(Lang.Text("Tools.Test.Clean.CloseGameFirst")));
                        return;
                    }

                    if (NetFacade.HasDownloadingTask())
                    {
                        HintService.Show(Hints.Info(Lang.Text("Tools.Test.Clean.WaitForDownload")));
                        return;
                    }

                    if (GameFolders.mcFolderList.Count == 0)
                        GameFolders.McFolderListLoader.Start();

                    if (States.Hint.CleanJunkFile <= 2)
                    {
                        if ((await DialogService.Instance.ShowAsync(
                                new TextDialogRequest
                                {
                                    Title = Lang.Text("Tools.Test.Clean.ConfirmTitle"),
                                    Content = Lang.Text("Tools.Test.Clean.ConfirmMessage"),
                                    Buttons = DialogButtons.OkCancel
                                })).Button
                            == 2)
                            return;
                        States.Hint.CleanJunkFile += 1;
                    }

                    var count = 0;
                    var cleanFolders = new List<DirectoryInfo>();
                    if (GameFolders.mcFolderList.Count == 0)
                        GameFolders.McFolderListLoader.WaitForExit();
                    foreach (var mcFolder in GameFolders.mcFolderList)
                    {
                        cleanFolders.Add(new DirectoryInfo(mcFolder.Location));
                        var versionsFolder = new DirectoryInfo(
                            Path.Combine(mcFolder.Location, "versions"));
                        if (versionsFolder.Exists)
                            cleanFolders.AddRange(versionsFolder.EnumerateDirectories());
                    }

                    foreach (var folder in cleanFolders)
                    {
                        count += _DeleteDirectory(
                            Path.Combine(folder.FullName, "crash-reports"));
                        count += _DeleteDirectory(Path.Combine(folder.FullName, "logs"));
                        foreach (var file in folder.EnumerateFiles("*"))
                            if (file.Name.StartsWith("hs_err_pid", StringComparison.Ordinal)
                                || file.Name.EndsWith(".log", StringComparison.OrdinalIgnoreCase)
                                || file.Name == "WailaErrorOutput.txt")
                            {
                                file.Delete();
                                count += 1;
                            }

                        count += folder
                            .EnumerateDirectories()
                            .Where(nativeFolder => nativeFolder.Name.EndsWith(
                                    "-natives",
                                    StringComparison.Ordinal)
                                || nativeFolder.Name == "natives-windows-x86_64")
                            .Sum(nativeFolder => _DeleteDirectory(nativeFolder.FullName));
                    }

                    count += _DeleteDirectory(LauncherPaths.Temp);
                    count += ApplicationRuntime.Current.Platform.ProcessCleanup
                        .CleanupAdditionalData();

                    if (count != 0)
                    {
                        await DialogService.Instance.ShowAsync(
                            new TextDialogRequest
                            {
                                Title = Lang.Text("Tools.Test.Clean.Cleared"),
                                Content = Lang.Text("Tools.Test.Clean.ClearedMessage", count),
                                Buttons = DialogButtons.Ok
                            });
                        UiInteraction.Restart();
                    }
                    else
                    {
                        HintService.Show(Hints.Info(Lang.Text("Tools.Test.Clean.NoFiles")));
                    }
                }
                catch (Exception ex)
                {
                    LauncherCommon.Log(
                        ex,
                        "清理垃圾失败",
                        LauncherLogLevel.Hint,
                        userSummary: Lang.Text("Tools.Test.Error.OperationFailed"));
                }
                finally
                {
                    LauncherCommon.RunInUi(() =>
                    {
                        if (Current is { } page)
                            page.ViewModel.CleanEnabled = true;
                    });
                }
            },
            "Rubbish Clear");
    }

    /// <summary>
    /// 删除目录并返回真正删除成功的文件数。与 WPF <c>Common.DeleteDirectory</c> 一样，
    /// 只在单个文件删除成功后计数，删除失败的目录不计入清理数量。
    /// </summary>
    private static int _DeleteDirectory(string path, bool ignoreIssue = true)
    {
        if (!Directory.Exists(path))
            return 0;

        var deletedCount = 0;
        string[] files;
        try
        {
            files = Directory.GetFiles(path);
        }
        catch (DirectoryNotFoundException ex)
        {
            LogWrapper.Warn(ex, "Tools", $"疑似为孤立符号链接，尝试直接删除（{path}）");
            try
            {
                Directory.Delete(path);
            }
            catch (Exception deleteEx)
            {
                LogWrapper.Warn(deleteEx, "Tools", $"清理目录失败：{path}");
            }

            return 0;
        }
        catch (Exception ex)
        {
            LogWrapper.Warn(ex, "Tools", $"读取目录失败：{path}");
            if (!ignoreIssue)
                throw;
            return 0;
        }

        foreach (var filePath in files)
            for (var attempt = 0; attempt < 2; attempt++)
                try
                {
                    File.Delete(filePath);
                    deletedCount++;
                    break;
                }
                catch (Exception ex)
                {
                    if (attempt == 0)
                    {
                        LogWrapper.Warn(ex, "Tools", $"删除文件失败，将在 0.3s 后重试（{filePath}）");
                        Thread.Sleep(300);
                        continue;
                    }

                    if (!ignoreIssue)
                        throw;
                    LogWrapper.Warn(ex, "Tools", $"删除文件失败（{filePath}）");
                }

        string[] directories;
        try
        {
            directories = Directory.GetDirectories(path);
        }
        catch (Exception ex)
        {
            LogWrapper.Warn(ex, "Tools", $"读取子目录失败：{path}");
            if (!ignoreIssue)
                throw;
            return deletedCount;
        }

        deletedCount += directories.Sum(directory => _DeleteDirectory(directory, ignoreIssue));

        for (var attempt = 0; attempt < 2; attempt++)
            try
            {
                Directory.Delete(path, true);
                break;
            }
            catch (Exception ex)
            {
                if (attempt == 0 && !LauncherCommon.RunInUi())
                {
                    LogWrapper.Warn(ex, "Tools", $"删除文件夹失败，将在 0.3s 后重试（{path}）");
                    Thread.Sleep(300);
                    continue;
                }

                if (!ignoreIssue)
                    throw;
                LogWrapper.Warn(ex, "Tools", $"删除文件夹失败（{path}）");
            }

        return deletedCount;
    }

    /// <summary>WPF <c>PageToolsTest.Jrrp</c> 的等价实现。</summary>
    public static async void ShowDailyFortune()
    {
        try
        {
            var random = new Random(GenerateDailySeed());
            var luckValue = random.Next(0, 101);
            var rating = GetRating(luckValue);
            var title = Lang.Text("Tools.Test.Luck.MsgboxTitle", Lang.Date(DateTime.Now, "d"));

            if (luckValue >= 60)
                await DialogService.Instance.ShowAsync(
                    new TextDialogRequest
                    {
                        Title = title,
                        Content = Lang.Text("Tools.Test.Luck.MessageGood", luckValue, rating),
                        Buttons = DialogButtons.Ok
                    });
            else
                await DialogService.Instance.ShowAsync(
                    new TextDialogRequest
                    {
                        Title = title,
                        Content = Lang.Text("Tools.Test.Luck.MessageBad", luckValue, rating),
                        Buttons = DialogButtons.Ok,
                        IsWarn = luckValue <= 30
                    });
        }
        catch (Exception ex)
        {
            LauncherCommon.Log(
                ex,
                "显示今日人品弹窗失败",
                LauncherLogLevel.Feedback,
                userSummary: Lang.Text("Tools.Test.Error.OperationFailed"));
        }
    }

    private static int GenerateDailySeed()
    {
        var datePart = DateTime.Today.ToString("yyyyMMdd", CultureInfo.InvariantCulture);
        return _Djb2Hash(datePart + Identify.LauncherId);
    }

    private static int _Djb2Hash(string text)
    {
        const long prime = 33L;
        var hash = text.Aggregate(
            5381L,
            (current, character) => (current * prime + character) % 0x100000000L);

        return (int)(hash & 0x7FFFFFFFL);
    }

    private static string GetRating(int luckValue)
    {
        var key = luckValue switch
        {
            100 => "Tools.Test.Luck.Rating100",
            >= 95 => "Tools.Test.Luck.Rating95",
            >= 90 => "Tools.Test.Luck.Rating90",
            >= 60 => "Tools.Test.Luck.Rating60",
            >= 40 => "Tools.Test.Luck.Rating40",
            >= 30 => "Tools.Test.Luck.Rating30",
            >= 10 => "Tools.Test.Luck.Rating10",
            _ => "Tools.Test.Luck.Rating0"
        };

        return Lang.Text(key);
    }
}
