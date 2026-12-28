using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using PCL.Core.App.Localization;
using PCL.Core.Logging;

namespace PCL.UI.Controls;

/// <summary>
///     字体选择器：列出系统字体并附带一项语言默认字体。
///     默认项使用 <see cref="LaunchFonts" /> 生成的字体链，语言切换后自动刷新；
///     选择结果通过 <see cref="SelectedFontTag" /> 与 <see cref="SelectionChanged" /> 对外暴露。
/// </summary>
public class FontSelector : ContentControl
{
    public delegate void SelectionChangedEventHandler(object sender, SelectionChangedEventArgs e);

    private const string LoadingFontTag = "\0loading";

    public static readonly StyledProperty<string?> TooltipProperty =
        AvaloniaProperty.Register<FontSelector, string?>(nameof(Tooltip));

    private readonly MyComboBox _comboFont;
    private bool _isInitializing;
    private bool _isListeningLanguageChanged;
    private bool _isRestoringSelection;
    private string? _pendingFontTag;
    private LocalizationFontProfile? _previewProfile;

    // 当前生效的字体标签：只有用户主动选择才会改变，程序性赋值与列表重建都不改写它。
    private string _currentTag = string.Empty;

    public FontSelector()
    {
        _comboFont = new MyComboBox
        {
            Name = "ComboFont",
            ItemTemplate = BuildItemTemplate(),
            MaxDropDownHeight = 300d,
            ItemsSource = CustomFontCollection,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Center
        };
        _comboFont.SelectionChanged += ComboFont_SelectionChanged;

        Content = _comboFont;
        HorizontalAlignment = HorizontalAlignment.Stretch;
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
        FeedbackTheme.AttachStyles(this);

        Loaded += (_, _) => FontSelector_Loaded();
        Unloaded += (_, _) => FontSelector_Unloaded();
    }

    public string? Tooltip
    {
        get => GetValue(TooltipProperty);
        set => SetValue(TooltipProperty, value);
    }

    public ObservableCollection<CustomFontProperties> CustomFontCollection { get; } = [];

    public string SelectedFontTag
    {
        get => _currentTag;
        set
        {
            var tag = value ?? string.Empty;
            if (CustomFontCollection.Count == 0
                || CustomFontCollection is [{ Tag: LoadingFontTag }])
            {
                _pendingFontTag = tag;
                return;
            }

            _isInitializing = true;
            try
            {
                var targetSelection = CustomFontCollection.FirstOrDefault(item => item.Tag == tag);
                if (targetSelection is null)
                {
                    _comboFont.SelectedIndex = 0;
                    _currentTag = (_comboFont.SelectedItem as CustomFontProperties)?.Tag ?? string.Empty;
                }
                else
                {
                    _comboFont.SelectedItem = targetSelection;
                    _currentTag = tag;
                }
            }
            finally
            {
                _isInitializing = false;
            }
        }
    }

    public event SelectionChangedEventHandler? SelectionChanged;

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);

        if (change.Property == TooltipProperty)
            ToolTip.SetTip(_comboFont, change.NewValue as string);
        else if (change.Property == IsEnabledProperty && change.NewValue is bool isEnabled)
            _comboFont.IsEnabled = isEnabled;
    }

    private static IDataTemplate BuildItemTemplate()
    {
        return new FuncDataTemplate<CustomFontProperties>((font, _) =>
        {
            var text = new TextBlock
            {
                TextAlignment = TextAlignment.Center
            };
            text.Bind(TextBlock.TextProperty, new Binding(nameof(CustomFontProperties.Name)));
            text.Bind(TextBlock.FontFamilyProperty, new Binding(nameof(CustomFontProperties.Font)));
            return text;
        });
    }

    private void FontSelector_Loaded()
    {
        StartListeningLanguageChanged();

        if (CustomFontCollection.Count == 0)
            LoadFonts();
        else
            RefreshFonts();
    }

    private void FontSelector_Unloaded()
    {
        StopListeningLanguageChanged();
    }

    private void StartListeningLanguageChanged()
    {
        if (_isListeningLanguageChanged)
            return;
        LocalizationService.LanguageChanged += LocalizationService_LanguageChanged;
        _isListeningLanguageChanged = true;
    }

    private void StopListeningLanguageChanged()
    {
        if (!_isListeningLanguageChanged)
            return;
        LocalizationService.LanguageChanged -= LocalizationService_LanguageChanged;
        _isListeningLanguageChanged = false;
    }

    private void LocalizationService_LanguageChanged()
    {
        RefreshFonts();
    }

    private void RefreshFonts()
    {
        if (!Dispatcher.UIThread.CheckAccess())
        {
            Dispatcher.UIThread.Post(RefreshFonts);
            return;
        }

        var defaultFont = GetDefaultFont();
        defaultFont?.NotifyNameChanged();
        if (_previewProfile == LocalizationService.CurrentLanguage.FontProfile) return;

        _previewProfile = LocalizationService.CurrentLanguage.FontProfile;
        defaultFont?.Font = LaunchFonts.Default;
        foreach (var item in CustomFontCollection)
            if (!string.IsNullOrEmpty(item.RawName))
                item.InvalidatePreview();
    }

    private void LoadFonts()
    {
        Dispatcher.UIThread.Post(() =>
        {
            try
            {
                LoadFontsCore();
            }
            catch (Exception ex)
            {
                LogWrapper.Warn(ex, "FontSelector", "加载系统字体失败，回退到默认字体");
                _comboFont.IsEnabled = IsEnabled;
                _isInitializing = false;
            }
        });
    }

    private void LoadFontsCore()
    {
        _isInitializing = true;
        CustomFontCollection.Add(
            new CustomFontProperties
            {
                NameKey = "Common.State.Loading",
                Tag = LoadingFontTag
            });
        _comboFont.SelectedIndex = 0;

        _previewProfile = LocalizationService.CurrentLanguage.FontProfile;
        var availableFonts = new List<string>();

        foreach (var font in FontManager.Current.SystemFonts)
            try
            {
                var name = font.Name;
                if (string.IsNullOrWhiteSpace(name))
                    continue;
                if (name.StartsWith("Global ", StringComparison.Ordinal))
                    continue;

                availableFonts.Add(name);
            }
            catch (Exception ex)
            {
                LogWrapper.Debug(ex, "FontSelector", $"[FontSelector] 发现了一个无法加载的异常的字体：{font}");
            }

        availableFonts.Sort(StringComparer.Ordinal);

        CustomFontCollection.Clear();
        CustomFontCollection.Add(
            new CustomFontProperties
            {
                NameKey = "Common.Option.Default",
                Font = LaunchFonts.Default,
                Tag = string.Empty
            });

        foreach (var font in availableFonts)
            CustomFontCollection.Add(
                new CustomFontProperties
                {
                    RawName = font,
                    Tag = font
                });

        if (_pendingFontTag is not null)
        {
            var pendingTag = _pendingFontTag;
            _pendingFontTag = null;
            SelectedFontTag = pendingTag;
        }

        _isInitializing = false;

        // 列表重建后下拉框可能停在旧下标上，回写既定字体，避免显示与配置不一致。
        RestoreSelection(_currentTag);
    }

    private void ComboFont_SelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        // 任何选择变更都会消费掉用户操作标记，避免标记残留到之后的程序性变更。
        var userInitiated = _comboFont.ConsumeUserSelection();
        if (_isInitializing || _isRestoringSelection)
            return;

        if (!userInitiated)
        {
            // 列表重建、默认值回填等程序性变更不得改写配置，并把下拉框恢复到既定字体。
            RestoreSelection(_currentTag);
            return;
        }

        _currentTag = (_comboFont.SelectedItem as CustomFontProperties)?.Tag ?? string.Empty;
        SelectionChanged?.Invoke(this, e);
    }

    /// <summary>把下拉框恢复到指定字体，用于抵消程序性选择带来的漂移。</summary>
    private void RestoreSelection(string tag)
    {
        if (string.Equals(tag, (_comboFont.SelectedItem as CustomFontProperties)?.Tag, StringComparison.Ordinal))
            return;

        var target = CustomFontCollection.FirstOrDefault(item => item.Tag == tag);
        if (target is null)
            return;

        _isRestoringSelection = true;
        try
        {
            _comboFont.SelectedItem = target;
        }
        finally
        {
            _isRestoringSelection = false;
        }
    }

    private CustomFontProperties? GetDefaultFont()
    {
        return CustomFontCollection.FirstOrDefault(item => string.IsNullOrEmpty(item.Tag));
    }

    public class CustomFontProperties : INotifyPropertyChanged
    {
        public string Name =>
            string.IsNullOrEmpty(NameKey)
                ? RawName
                : Lang.Text(NameKey);

        public string RawName
        {
            get;
            init => SetField(ref field, value);
        } = string.Empty;

        public string? NameKey
        {
            get;
            set => SetField(ref field, value);
        }

        private FontFamily? _font;

        public FontFamily Font
        {
            get =>
                _font ??= string.IsNullOrEmpty(RawName)
                    ? FontFamily.Default
                    : LaunchFonts.BuildPreviewFont(RawName);
            set => SetField(ref _font, value);
        }

        internal void InvalidatePreview()
        {
            if (_font is null)
                return;
            _font = null;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Font)));
        }

        public string Tag
        {
            get;
            set => SetField(ref field, value);
        } = string.Empty;

        public event PropertyChangedEventHandler? PropertyChanged;

        public void NotifyNameChanged()
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Name)));
        }

        private void SetField<T>(
            ref T field,
            T value,
            [CallerMemberName] string? propertyName = null)
        {
            if (EqualityComparer<T>.Default.Equals(field, value)) return;
            field = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }
}