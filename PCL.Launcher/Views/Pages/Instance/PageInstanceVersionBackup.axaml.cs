using System.Globalization;
using System.Text.Json.Nodes;
using PCL.Core.App.Localization;
using PCL.Core.IO;
using PCL.Core.UI.Dialogs;
using PCL.Core.UI.Hints;
using PCL.Navigation;
using PCL.UI.Controls;

namespace PCL.Views.Pages.Instance;

/// <summary>
/// 版本文件备份页：列出原版版本文件的全部备份（含旧版遗留的单份备份），展示所选备份相对当前
/// 版本文件的差异摘要，确认后恢复。恢复前会把当前文件（存在时）另存为备份，因此恢复本身也可撤销。
/// </summary>
public partial class PageInstanceVersionBackup : MyPageRight, IRefreshable
{
    private readonly List<VersionFileBackup> _backups = [];
    private McInstance? _instance;
    private string? _localPath;
    private bool _restoring;
    private bool _syncing;
    private string? _vanillaName;

    public PageInstanceVersionBackup()
    {
        InitializeComponent();
        PanScroll = PanBack;
        ComboBackups.SelectionChanged += (_, _) =>
        {
            if (!_syncing)
                UpdateSummary();
        };
        BtnRestore.Click += (_, _) => _ = RestoreAsync();
    }

    public void Refresh()
    {
        Reload();
    }

    public override void OnNavigatedTo(PageParameter? parameter)
    {
        PanBack.ScrollToHome();
        _instance = InstancePageHelper.ResolveInstance(parameter);
        Reload();
    }

    private void Reload()
    {
        _syncing = true;
        try
        {
            _vanillaName = _instance is null ? null : VersionJsonSync.ResolveVanillaName(_instance);
            _localPath = string.IsNullOrWhiteSpace(_vanillaName)
                ? null
                : VersionJsonSync.GetVanillaJsonPath(_vanillaName);
            _backups.Clear();
            ComboBackups.Items.Clear();
            ComboBackups.SelectedItem = null;
            CardSummary.IsVisible = false;

            if (string.IsNullOrWhiteSpace(_vanillaName)
                || string.IsNullOrWhiteSpace(_localPath)
                || !File.Exists(_localPath))
            {
                TextVanilla.Text = string.Empty;
                TextUnavailable.IsVisible = true;
                TextEmpty.IsVisible = false;
                return;
            }

            TextUnavailable.IsVisible = false;
            TextVanilla.Text = Lang.Text(
                "Instance.Backup.List.Desc",
                _vanillaName,
                VersionFileBackupStore.MaxBackups);
            _backups.AddRange(VersionFileBackupStore.List(_localPath));

            foreach (var backup in _backups)
            {
                ComboBackups.Items.Add(
                    new MyComboBoxItem
                    {
                        Content = FormatItem(backup),
                        Tag = backup
                    });
            }

            TextEmpty.IsVisible = _backups.Count == 0;
            if (_backups.Count > 0)
                ComboBackups.SelectedIndex = 0;
        }
        finally
        {
            _syncing = false;
        }

        if (_backups.Count > 0)
            UpdateSummary();
    }

    private void UpdateSummary()
    {
        if (ComboBackups.SelectedItem is not MyComboBoxItem { Tag: VersionFileBackup backup }
            || string.IsNullOrWhiteSpace(_localPath))
        {
            CardSummary.IsVisible = false;
            return;
        }

        CardSummary.IsVisible = true;
        TextMeta.Text = FormatMeta(backup);
        TextHeading.IsVisible = true;

        var backupJson = VersionFileBackupStore.ReadJson(backup.Path, out var error);
        if (backupJson is null)
        {
            TextHeading.IsVisible = false;
            TextDiff.Text = error ?? Lang.Text("Instance.Backup.Summary.Corrupt");
            BtnRestore.IsEnabled = false;
            return;
        }

        BtnRestore.IsEnabled = true;
        if (!File.Exists(_localPath))
        {
            TextDiff.Text = Lang.Text("Instance.Backup.Summary.CurrentMissing");
            return;
        }

        JsonObject? currentJson = null;
        try
        {
            currentJson = LauncherCommon.GetJson(Files.ReadAllTextOrEmpty(_localPath)) as JsonObject;
        }
        catch (Exception ex)
        {
            LauncherCommon.Log(ex, "读取当前版本文件失败：" + _localPath, LauncherLogLevel.Debug);
        }

        if (currentJson is null)
        {
            TextDiff.Text = Lang.Text("Instance.Backup.Summary.CurrentInvalid");
            return;
        }

        var diff = VersionJsonSync.DiffForRestore(currentJson, backupJson);
        TextDiff.Text = diff.Count == 0
            ? Lang.Text("Instance.Backup.Summary.Same")
            : string.Join("\n", diff);
    }

    private async Task RestoreAsync()
    {
        if (_restoring
            || _instance is null
            || _localPath is null
            || _vanillaName is null
            || ComboBackups.SelectedItem is not MyComboBoxItem { Tag: VersionFileBackup backup })
            return;

        _restoring = true;
        BtnRestore.IsEnabled = false;
        try
        {
            var dialog = await DialogService.Instance.ShowAsync(
                new TextDialogRequest
                {
                    Title = Lang.Text("Instance.Backup.Restore.ConfirmTitle"),
                    Content = Lang.Text(
                        "Instance.Backup.Restore.ConfirmContent",
                        FormatMeta(backup),
                        _vanillaName,
                        TextDiff.Text ?? string.Empty),
                    Buttons = DialogButtons.OkCancel,
                    IsWarn = true
                });
            if (!dialog.IsConfirmed)
                return;

            var error = await Task.Run(() => VersionFileBackupStore.Restore(_localPath, backup));
            if (error is not null)
            {
                HintService.Show(Hints.Error(Lang.Text("Instance.Backup.Hint.Failed", error)));
                return;
            }

            HintService.Show(Hints.Success(Lang.Text("Instance.Backup.Hint.Success", _vanillaName)));
            ReloadInstance(_instance);
            Reload();
        }
        catch (Exception ex)
        {
            InstancePageHelper.ReportError("Instance.Backup.Error.OperationFailed", ex);
        }
        finally
        {
            _restoring = false;
            BtnRestore.IsEnabled = ComboBackups.SelectedItem is MyComboBoxItem { Tag: VersionFileBackup };
        }
    }

    private void ReloadInstance(McInstance instance)
    {
        try
        {
            var reloaded = new McInstance(instance.PathInstance).Load();
            _instance = reloaded;
            PageInstanceLeft.SetCurrentInstance(reloaded);
            if (InstanceList.McMcInstanceSelected is not null
                && InstanceList.McMcInstanceSelected.PathInstance == reloaded.PathInstance)
                InstanceList.McMcInstanceSelected = reloaded;
        }
        catch (Exception ex)
        {
            LauncherCommon.Log(ex, "恢复版本文件后重载实例失败", LauncherLogLevel.Debug);
        }
    }

    private static string FormatItem(VersionFileBackup backup)
    {
        return Lang.Text(
            "Instance.Backup.Item.Format",
            FormatTime(backup),
            KindLabel(backup.Kind),
            InstancePageHelper.FormatSize(backup.Size));
    }

    private static string FormatMeta(VersionFileBackup backup)
    {
        return Lang.Text(
            "Instance.Backup.Summary.Meta",
            FormatTime(backup),
            KindLabel(backup.Kind),
            InstancePageHelper.FormatSize(backup.Size));
    }

    private static string FormatTime(VersionFileBackup backup)
    {
        return backup.CreatedAt.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
    }

    private static string KindLabel(VersionFileBackupKind kind)
    {
        return Lang.Text(
            kind switch
            {
                VersionFileBackupKind.Sync => "Instance.Backup.Kind.Sync",
                VersionFileBackupKind.FreeTypeUpgrade => "Instance.Backup.Kind.FreeTypeUpgrade",
                VersionFileBackupKind.PreRestore => "Instance.Backup.Kind.PreRestore",
                VersionFileBackupKind.Repair => "Instance.Backup.Kind.Repair",
                _ => "Instance.Backup.Kind.Legacy"
            });
    }
}
