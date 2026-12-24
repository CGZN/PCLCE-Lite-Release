using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Layout;
using Avalonia.Markup.Xaml.MarkupExtensions;
using Avalonia.VisualTree;
using PCL.Core.App;
using PCL.Core.App.Configuration;
using PCL.Core.App.Localization;
using PCL.Core.Platform;
using PCL.Core.UI;
using PCL.Core.UI.Hints;
using PCL.Navigation;
using PCL.UI.Controls;
using PCL.UI.Controls.Common;
using PCL.Views.Pages.Launch;
using PCL.Views.Shell;

namespace PCL.Views.Pages.Setup;

/// <summary>
/// 外观设置页：窗口透明度、深浅色模式、配色主题、字体、标题栏类型、背景与功能隐藏。 状态与配置写入由
/// <see cref="PageSetupUIViewModel" /> 承担；页面负责动态控件构建、文件选择与标题栏刷新。
/// </summary>
public partial class PageSetupUI : MyPageRight, ISetupResetPage
{
    private static readonly (string Tag, string Key)[] ThemeColorKeys =
    [
        (nameof(ColorTheme.SkyBlue), "Setup.Ui.Theme.Color.SkyBlue"),
        (nameof(ColorTheme.CatBlue), "Setup.Ui.Theme.Color.CatBlue"),
        (nameof(ColorTheme.DeathBlue), "Setup.Ui.Theme.Color.CrashBlue"),
        (nameof(ColorTheme.HmclBlue), "Setup.Ui.Theme.Color.Hmcl")
    ];

    private readonly List<MyCheckBox> _hideChecks = [];
    private readonly MyRadioBox[] _logoTypeRadios;
    private bool _loaded;
    private bool _reloading;
    private bool _selectingLogo;

    public PageSetupUI()
    {
        InitializeComponent();
        PanScroll = PanBack;
        DataContext = ViewModel;

        _logoTypeRadios = [RadioLogoType0, RadioLogoType1, RadioLogoType2, RadioLogoType3];

        SliderLauncherOpacity.getHintText =
            new Func<object, object>(PageSetupUIViewModel.FormatLauncherOpacityHint);
        SliderBackgroundOpacity.getHintText =
            new Func<object, object>(PageSetupUIViewModel.FormatBackgroundOpacityHint);
        SliderBackgroundBlur.getHintText =
            new Func<object, object>(PageSetupUIViewModel.FormatPixelHint);

        CheckLockWindowSize.Change += (_, _) => WriteIfReady(() =>
            Config.Preference.LockWindowSize = CheckLockWindowSize.Checked == true);
        CheckShowHomepageTrivia.Change += (_, _) => WriteIfReady(() =>
            Config.Preference.ShowHomepageTrivia = CheckShowHomepageTrivia.Checked == true);
        CheckBackgroundColorful.Change += (_, _) => WriteIfReady(() =>
            Config.Preference.Background.BackgroundColorful =
                CheckBackgroundColorful.Checked == true);
        CheckLogoLeft.Change += (_, _) => WriteIfReady(() =>
            Config.Preference.TopBarLeftAlign = CheckLogoLeft.Checked == true);

        foreach (var (index, radio) in _logoTypeRadios.Index())
            radio.Check += (_, _) => WriteIfReady(() =>
            {
                if (!radio.Checked) return;
                Config.Preference.WindowTitleType = (LauncherTitleType)index;
                RefreshLogoPanels();
                RefreshTitleBar();
            });

        ComboUiFont.SelectionChanged += (_, _) =>
            WriteIfReady(() => Config.Preference.Font = ComboUiFont.SelectedFontTag);

        BtnLogoChange.Click += (_, _) => OnChangeLogo();
        BtnLogoDelete.Click += (_, _) => OnDeleteLogo();
        BtnBackgroundOpen.Click += (_, _) => OpenBackgroundFolder();
        BtnBackgroundRefresh.Click += (_, _) =>
        {
            BackgroundHost.RequestRefresh();
            RefreshBackgroundState();
            HintService.Show(Hints.Info(Lang.Text("Setup.Ui.Background.Refresh"), false));
        };
        BtnBackgroundClear.Click += async (_, _) => await ClearBackgroundAsync();
        BuildHideGrid();
        BuildThemeColorItems();

        HiddenFeatureState.Changed += OnHiddenFeatureStateChanged;

        Loaded += (_, _) =>
        {
            if (_loaded) return;
            _loaded = true;
            Reload();
        };
    }

    public PageSetupUIViewModel ViewModel { get; } = new();

    public void Reset()
    {
        try
        {
            Config.Preference.Reset();
            Reload();
            HiddenFeatureState.Notify();
            HintService.Show(Hints.Success(Lang.Text("Setup.Ui.Initialized"), false));
        }
        catch (Exception ex)
        {
            LauncherCommon.Log(
                ex,
                Lang.Text("Setup.Ui.Error.InitFailed"),
                LauncherLogLevel.Msgbox,
                userSummary: Lang.Text("Setup.Ui.Error.InitFailed"));
        }
    }

    public override void OnNavigatedTo(PageParameter? parameter)
    {
        PanBack.ScrollToHome();
        if (_loaded) Reload();
        RefreshBackgroundState();
    }

    public override void OnNavigatedFrom()
    {
    }

    public void Reload()
    {
        _reloading = true;
        try
        {
            ViewModel.Reload(Math.Max(1, ComboLightColor.ItemCount));
            CheckLockWindowSize.Checked = Config.Preference.LockWindowSize;
            CheckShowHomepageTrivia.Checked = Config.Preference.ShowHomepageTrivia;

            ComboUiFont.SelectedFontTag = Config.Preference.Font;

            CheckBackgroundColorful.Checked = Config.Preference.Background.BackgroundColorful;

            CheckLogoLeft.Checked = Config.Preference.TopBarLeftAlign;
            _RefreshLogoRadios();

            RefreshFeatureHideState();
            ReloadHideChecks();
        }
        finally
        {
            _reloading = false;
        }

        RefreshBackgroundState();
    }

    private void WriteIfReady(Action action)
    {
        if (_reloading) return;
        try
        {
            action();
        }
        catch (Exception ex)
        {
            LauncherCommon.Log(ex, Lang.Text("Setup.Ui.Error.LoadFailed"));
        }
    }

    #region 主题色

    private void BuildThemeColorItems()
    {
        var count = Basics.IsAprilFool ? ThemeColorKeys.Length : ThemeColorKeys.Length - 1;
        foreach (var combo in new[]
                 {
                     ComboLightColor,
                     ComboDarkColor
                 })
        {
            combo.Items.Clear();
            for (var i = 0; i < count; i++)
            {
                var item = new MyComboBoxItem();
                item.SetLocalizedValue(
                    ContentControl.ContentProperty,
                    ThemeColorKeys[i].Key);
                combo.Items.Add(item);
            }
        }
    }

    #endregion

    #region 标题栏

    private void RefreshLogoPanels()
    {
        var type = Config.Preference.WindowTitleType;
        CheckLogoLeft.IsVisible = type == LauncherTitleType.None;
        PanLogoText.IsVisible = type == LauncherTitleType.Text;
        PanLogoChange.IsVisible = type == LauncherTitleType.Image;
    }

    private void _RefreshLogoRadios()
    {
        var type = (int)Config.Preference.WindowTitleType;
        var reloading = _reloading;
        _reloading = true;
        try
        {
            if (type >= 0 && type < _logoTypeRadios.Length)
                _logoTypeRadios[type].SetChecked(true, false);
        }
        finally
        {
            _reloading = reloading;
        }

        RefreshLogoPanels();
    }

    private static void RefreshTitleBar()
    {
        var window = Application.Current?.ApplicationLifetime is
            IClassicDesktopStyleApplicationLifetime desktop
            ? desktop.MainWindow
            : null;
        var titleBar = window?.GetVisualDescendants().OfType<TitleBar>().FirstOrDefault();
        if (titleBar is null) return;
        titleBar.RefreshTitleAppearance();
        if (Config.Preference.WindowTitleType == LauncherTitleType.Image
            && titleBar.FindControl<MyImage>("ImageTitleLogo") is { } image)
        {
            image.Source = null;
            image.Source = LogoPath;
        }
    }

    #endregion

    #region 背景

    private static string BackgroundFolder => Path.Combine(Paths.Data, "Pictures");

    private void RefreshBackgroundState()
    {
        try
        {
            var count = PageSetupUIViewModel.CountContentFiles(BackgroundFolder);
            var show = count > 0;
            ViewModel.ApplyBackgroundState(show, count);
        }
        catch (Exception ex)
        {
            LauncherCommon.Log(ex, "刷新背景状态失败");
        }
    }

    private static void OpenFolder(string folder)
    {
        Directory.CreateDirectory(folder);
        Basics.OpenPath(folder);
    }

    private static void OpenBackgroundFolder()
    {
        OpenFolder(BackgroundFolder);
    }

    private async Task ClearBackgroundAsync()
    {
        ViewModel.BackgroundClearEnabled = false;
        try
        {
            if (!await ViewModel.ConfirmBackgroundClearAsync()) return;
            // 先释放当前图片句柄，避免 Windows 上文件仍被占用导致删除失败。
            BackgroundHost.Current?.Clear();
            await Task.Run(() =>
            {
                if (Directory.Exists(BackgroundFolder))
                    Directory.Delete(BackgroundFolder, true);
                Directory.CreateDirectory(BackgroundFolder);
            });
            BackgroundHost.RequestRefresh();
            RefreshBackgroundState();
            HintService.Show(Hints.Success(Lang.Text("Setup.Ui.Background.Clear.Success")));
        }
        catch (Exception ex)
        {
            LauncherCommon.Log(
                ex,
                "清空背景内容失败",
                LauncherLogLevel.Feedback,
                userSummary: Lang.Text("Setup.Ui.Error.OperationFailed"));
        }
        finally
        {
            ViewModel.BackgroundClearEnabled = true;
        }
    }

    #endregion

    #region 标题栏图片

    private static string LogoPath => Path.Combine(Paths.Data, "Logo.png");

    private static async void OnChangeLogo()
    {
        var fileName = await SystemDialogs.SelectFileAsync(
            Lang.Text("Setup.Ui.ImageFile.Filter"),
            Lang.Text("Setup.Ui.ImageFile.SelectTitle"));
        if (string.IsNullOrEmpty(fileName)) return;
        try
        {
            File.Copy(fileName, LogoPath, true);
            RefreshTitleBar();
        }
        catch (Exception ex)
        {
            LauncherCommon.Log(
                ex,
                "设置标题栏图片失败",
                LauncherLogLevel.Msgbox,
                userSummary: Lang.Text("Setup.Ui.Error.OperationFailed"));
        }
    }

    private async void RadioLogoType3_PreviewCheck(object? sender, RouteEventArgs e)
    {
        if (_selectingLogo || !e.raiseByMouse || AnimationService.IsSuspended) return;
        if (File.Exists(LogoPath))
        {
            RefreshTitleBar();
            return;
        }

        _selectingLogo = true;
        try
        {
            var fileName = await SystemDialogs.SelectFileAsync(
                Lang.Text("Setup.Ui.ImageFile.Filter"),
                Lang.Text("Setup.Ui.ImageFile.SelectTitle"));
            if (string.IsNullOrEmpty(fileName))
            {
                e.handled = true;
                return;
            }

            try
            {
                File.Copy(fileName, LogoPath, true);
                RefreshTitleBar();
            }
            catch (Exception ex)
            {
                LauncherCommon.Log(
                    ex,
                    "复制标题栏图片失败",
                    LauncherLogLevel.Msgbox,
                    userSummary: Lang.Text("Setup.Ui.Error.OperationFailed"));
                e.handled = true;
            }
        }
        finally
        {
            _selectingLogo = false;
        }
    }

    private void OnDeleteLogo()
    {
        try
        {
            if (File.Exists(LogoPath)) File.Delete(LogoPath);
            Config.Preference.WindowTitleType = LauncherTitleType.Default;
            RadioLogoType1.SetChecked(true, true);
            RefreshTitleBar();
            HintService.Show(Hints.Success(Lang.Text("Setup.Ui.Logo.Clear.Success")));
        }
        catch (Exception ex)
        {
            LauncherCommon.Log(
                ex,
                "清空标题栏图片失败",
                LauncherLogLevel.Msgbox,
                userSummary: Lang.Text("Setup.Ui.Error.OperationFailed"));
        }
    }

    #endregion

    #region 功能隐藏

    private void OnHiddenFeatureStateChanged()
    {
        RefreshFeatureHideState();
    }

    private void RefreshFeatureHideState()
    {
        try
        {
            ViewModel.ApplyFeatureHideState(
                HiddenFeatureState.ForceShow,
                Config.Preference.Hide.FunctionHidden);
        }
        catch (Exception)
        {
            ViewModel.FeatureHideVisible = true;
        }
    }

    private void ReloadHideChecks()
    {
        foreach (var check in _hideChecks)
        {
            if (check.Tag is not string tag) continue;
            if (ConfigService.TryGetConfigItemNoType(tag, out var item)
                && item.GetValueNoType() is bool value)
                check.Checked = value;
        }
    }

    private void BuildHideGrid()
    {
        PanHidePanel.Children.Clear();
        _hideChecks.Clear();

        AddHideGroup(
            "Setup.Ui.FeatureHide.MainPage",
            true,
            [
                new HideCheckDefinition(
                    "UiHiddenPageDownload",
                    "Setup.Ui.FeatureHide.Item.Download"),
                new HideCheckDefinition("UiHiddenPageSetup", "Setup.Ui.FeatureHide.Item.Settings"),
                new HideCheckDefinition("UiHiddenPageTools", "Setup.Ui.FeatureHide.Item.Tools")
            ]);

        AddHideGroup(
            "Setup.Ui.FeatureHide.SubSetup",
            false,
            [
                new HideCheckDefinition("UiHiddenSetupLaunch", "Setup.Ui.FeatureHide.Item.Launch"),
                new HideCheckDefinition("UiHiddenSetupJava", "Setup.Ui.FeatureHide.Item.Java"),
                new HideCheckDefinition(
                    "UiHiddenSetupGameManage",
                    "Setup.Ui.FeatureHide.Item.GameManage"),
                new HideCheckDefinition("UiHiddenSetupUi", "Setup.Ui.FeatureHide.Item.Ui"),
                new HideCheckDefinition(
                    "UiHiddenSetupLauncherLanguage",
                    "Setup.Ui.FeatureHide.Item.Language"),
                new HideCheckDefinition("UiHiddenLauncherMisc", "Setup.Ui.FeatureHide.Item.Misc"),
                new HideCheckDefinition("UiHiddenSetupAbout", "Setup.Ui.FeatureHide.Item.About"),
                new HideCheckDefinition("UiHiddenSetupLog", "Setup.Ui.FeatureHide.Item.Log")
            ]);

        AddHideGroup(
            "Setup.Ui.FeatureHide.SubTools",
            false,
            [
                new HideCheckDefinition("UiHiddenToolsTest", "Setup.Ui.FeatureHide.Item.Toolbox")
            ]);

        AddHideGroup(
            "Setup.Ui.FeatureHide.SubInstance",
            false,
            [
                new HideCheckDefinition("UiHiddenVersionEdit", "Setup.Ui.FeatureHide.Item.Edit"),
                new HideCheckDefinition(
                    "UiHiddenVersionExport",
                    "Setup.Ui.FeatureHide.Item.Export"),
                new HideCheckDefinition("UiHiddenVersionSave", "Setup.Ui.FeatureHide.Item.Save"),
                new HideCheckDefinition(
                    "UiHiddenVersionScreenshot",
                    "Setup.Ui.FeatureHide.Item.Screenshot"),
                new HideCheckDefinition("UiHiddenVersionMod", null, "Mod"),
                new HideCheckDefinition(
                    "UiHiddenVersionResourcePack",
                    "Setup.Ui.FeatureHide.Item.ResourcePack"),
                new HideCheckDefinition(
                    "UiHiddenVersionShader",
                    "Setup.Ui.FeatureHide.Item.Shader"),
                new HideCheckDefinition(
                    "UiHiddenVersionSchematic",
                    "Setup.Ui.FeatureHide.Item.Schematic")
            ]);

        AddHideGroup(
            "Setup.Ui.FeatureHide.SpecificFeature",
            false,
            [
                new HideCheckDefinition(
                    "UiHiddenFunctionSelect",
                    "Setup.Ui.FeatureHide.Item.InstanceSelect",
                    TooltipKey: "Setup.Ui.FeatureHide.Item.InstanceSelect.ToolTip"),
                new HideCheckDefinition(
                    "UiHiddenFunctionModUpdate",
                    "Setup.Ui.FeatureHide.Item.ModUpdate",
                    TooltipKey: "Setup.Ui.FeatureHide.Item.ModUpdate.ToolTip"),
                new HideCheckDefinition(
                    "UiHiddenFunctionHidden",
                    "Setup.Ui.FeatureHide.Item.FeatureHide",
                    TooltipKey: "Setup.Ui.FeatureHide.Item.FeatureHide.ToolTip")
            ]);

        var previous = _reloading;
        _reloading = true;
        try
        {
            ReloadHideChecks();
        }
        finally
        {
            _reloading = previous;
        }
    }

    private void AddHideGroup(
        string titleKey,
        bool isFirst,
        IReadOnlyList<HideCheckDefinition> items)
    {
        var title = new TextBlock
        {
            Margin = new Thickness(0d, isFirst ? 4d : 12d, 0d, 4d),
            FontSize = 12d,
            Opacity = 0.6d
        };
        title.SetLocalizedValue(TextBlock.TextProperty, titleKey);
        PanHidePanel.Children.Add(title);

        var wrap = new WrapPanel();
        foreach (var item in items)
            wrap.Children.Add(CreateHideCheck(item));
        PanHidePanel.Children.Add(wrap);
    }

    private MyCheckBox CreateHideCheck(HideCheckDefinition definition)
    {
        var check = new MyCheckBox
        {
            Height = 22d,
            Margin = new Thickness(0d, 0d, 12d, 4d),
            VerticalAlignment = VerticalAlignment.Center,
            Tag = definition.ConfigKey
        };
        if (definition.Literal is not null)
            check.Text = definition.Literal;
        else
            check.SetLocalizedValue(MyCheckBox.TextProperty, definition.LangKey!);
        if (definition.TooltipKey is not null)
            check.SetLocalizedValue(ToolTip.TipProperty, definition.TooltipKey);
        check.Change += (_, _) =>
        {
            if (_reloading || check.Tag is not string tag) return;
            ConfigService.TrySetValue(tag, check.Checked == true);
            PageSetupLeft.NotifyHiddenSettingChanged();
            if (tag == "UiHiddenFunctionHidden")
                RefreshFeatureHideState();
            else
                HiddenFeatureState.Notify();
        };
        _hideChecks.Add(check);
        return check;
    }

    private readonly record struct HideCheckDefinition(
        string ConfigKey,
        string? LangKey,
        string? Literal = null,
        string? TooltipKey = null);

    #endregion
}