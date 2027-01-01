using System.Collections.ObjectModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using FluentValidation;
using PCL.Core.Utils.Validate;
using PCL.UI.Controls.Behaviors;


using Avalonia.Animation.Easings;namespace PCL.UI.Controls;

/// <summary>
///     带验证的输入文本框。
///     保留 <see cref="HintText" />（映射原生 PlaceholderText）、
///     <see cref="ValidateRules" />/<see cref="ValidateResult" />/<see cref="IsValidated" /> 验证体系、
///     <see cref="ValidateChanged" />/<see cref="ValidatedTextChanged" /> 事件与
///     <see cref="HasBackground" />/<see cref="CornerRadius" /> 视觉开关。
///     验证失败时在输入框下方展开错误文本层（模板中的 PART_Error）；
///     边框、底色与文字颜色经 新动画引擎 过渡。
/// </summary>
public class MyTextBox : TextBox
{
    public delegate void ValidateChangedEventHandler(object sender, EventArgs e);

    private const int AnimationTimeOfFocus = 10;
    private const int AnimationTimeOfMouseIn = 100;
    private const int AnimationTimeOfMouseOut = 100;
    private const int AnimationTimeOfError = 200;
    private const int AnimationTimeOfDisabled = 200;
    private const int AnimationTimeOfValidate = 150;
    private const int ValidateDebounceMilliseconds = 200;

    public static readonly StyledProperty<string> ValidateResultProperty =
        AvaloniaProperty.Register<MyTextBox, string>(
            nameof(ValidateResult),
            string.Empty);

    public static readonly DirectProperty<MyTextBox, bool> IsValidatedProperty =
        AvaloniaProperty.RegisterDirect<MyTextBox, bool>(
            nameof(IsValidated),
            textBox => textBox.IsValidated);

    public static readonly StyledProperty<string> HintTextProperty =
        AvaloniaProperty.Register<MyTextBox, string>(
            nameof(HintText),
            string.Empty);

    // 基础

    public int Uuid = InputTheme.NewUuid();

    private readonly DispatcherTimer _validateTimer;
    private TextBlock? _errorText;
    private TextChangedEventArgs? _pendingTextChanged;
    private bool _isErrorVisible;
    private bool _isTextChangedFromUser;
    private bool _isValidated = true;
    private ValidateState _shownValidateResult = ValidateState.NotInited;
    private Collection<IValidator<string>> _validateRules = [];

    /// <summary>
    ///     额外控件初始化事件表，用于同步 TextChanged。
    /// </summary>
    public List<EventHandler<TextChangedEventArgs>> changedEventList = [];

    static MyTextBox()
    {
        ClipboardInterceptor.Enable();
    }

    public MyTextBox()
    {
        _validateTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(ValidateDebounceMilliseconds)
        };
        _validateTimer.Tick += (_, _) => Validate();

        using (AnimationService.SuspendControl())
        {
            BorderThickness = new Thickness(1d);
            FontSize = 13d;
            MinHeight = 28d;
            CornerRadius = new CornerRadius(3d);
            VerticalContentAlignment = VerticalAlignment.Center;
            ContainerTheme.BindDynamic(this, SelectionBrushProperty, "ColorBrushTextBoxSelection");
        }

        TextChanged += OnTextChanged;

        KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter && _validateTimer.IsEnabled)
                Validate();
        };

        PointerEntered += (_, _) => RefreshColor();
        PointerExited += (_, _) => RefreshColor();
        GotFocus += (_, _) => RefreshColor();
        LostFocus += (_, _) =>
        {
            if (_validateTimer.IsEnabled)
                Validate();
            RefreshColor();
        };
        Loaded += (_, _) =>
        {
            UpdateHintText();
            Validate();
            RefreshColor(false);
            RefreshTextColor(false);
        };
        Unloaded += (_, _) =>
        {
            _validateTimer.Stop();
            _pendingTextChanged = null;
            StopAnimations();
        };
    }

    private string BorderColorKey => InputAnimation.Key("MyTextBox BorderColor", Uuid);
    private string BackgroundColorKey => InputAnimation.Key("MyTextBox BackgroundColor", Uuid);
    private string TextColorKey => InputAnimation.Key("MyTextBox TextColor", Uuid);
    private string ErrorLayerKey => InputAnimation.Key("MyTextBox ErrorLayer", Uuid);

    // 自定义属性

    /// <summary>
    ///     是否绘制背景；为 <c>false</c> 时背景透明（用于内嵌输入）。
    /// </summary>
    public bool HasBackground { get; set; } = true;

    /// <summary>
    ///     验证失败时是否展示错误文本。
    /// </summary>
    public bool ShowValidateResult { get; set; } = true;

    /// <summary>
    ///     输入验证结果。若为空字符串则无错误，否则为第一个错误原因。
    /// </summary>
    public string ValidateResult
    {
        get => GetValue(ValidateResultProperty);
        set => SetValue(ValidateResultProperty, value);
    }

    /// <summary>
    ///     是否通过了输入验证。
    /// </summary>
    public bool IsValidated => _isValidated && !_validateTimer.IsEnabled;

    /// <summary>
    ///     输入验证的规则。
    /// </summary>
    public Collection<IValidator<string>> ValidateRules
    {
        get => _validateRules;
        set
        {
            _validateRules = value ?? [];
            Validate();
        }
    }

    public string HintText
    {
        get => GetValue(HintTextProperty);
        set => SetValue(HintTextProperty, value);
    }

    /// <summary>
    ///     额外的文本校验器：返回非空字符串即视为校验失败。
    ///     优先于 <see cref="ValidateRules" />，用于只提示首个错误的轻量校验。
    /// </summary>
    internal Func<string, string?>? TextValidator { get; set; }

    /// <summary>
    ///     输入验证状态改变。
    /// </summary>
    public event ValidateChangedEventHandler? ValidateChanged;

    /// <summary>
    ///     通过验证的文本变化事件。
    /// </summary>
    public event EventHandler<TextChangedEventArgs>? ValidatedTextChanged
    {
        add
        {
            if (value is not null)
                changedEventList.Add(value);
        }
        remove
        {
            if (value is not null)
                changedEventList.Remove(value);
        }
    }

    // 模板

    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        base.OnApplyTemplate(e);

        // 错误文本由 ControlTheme 的 PART_Error 承载：与输入区一同参与模板测量，
        // 高度在 0 与 21 之间切换，布局随模板自动更新。
        _errorText = e.NameScope.Find<TextBlock>("PART_Error");
        _isErrorVisible = false;
        UpdateErrorLayer(false);
    }

    // 输入验证

    /// <summary>
    ///     进行输入验证。
    /// </summary>
    public void Validate()
    {
        _validateTimer.Stop();
        var pendingTextChanged = _pendingTextChanged;
        _pendingTextChanged = null;

        // 先刷新原始结果，再计算显示状态，避免 IsValidated 的防抖判断干扰
        var stringResult = GetValidateResult();
        ValidateResult = stringResult;
        _isValidated = string.IsNullOrEmpty(stringResult);

        var newState = IsValidated
            ? ValidateState.Success
            : _isTextChangedFromUser
                ? ValidateState.FailedAndShowDetail
                : ValidateState.FailedButTextNotChanged;

        var stateChanged = _shownValidateResult != newState;
        _shownValidateResult = newState;

        if (stateChanged)
            UpdateErrorLayer(true);

        RefreshColor();
        RefreshTextColor();

        if (stateChanged)
            ValidateChanged?.Invoke(this, EventArgs.Empty);

        if (!IsValidated)
            return;

        foreach (var handler in changedEventList.ToArray())
            handler(this, pendingTextChanged ?? new TextChangedEventArgs(TextChangedEvent));
    }

    private void OnTextChanged(object? sender, TextChangedEventArgs e)
    {
        UpdateHintText();

        // 改变输入记录
        _isTextChangedFromUser = IsLoaded;
        _pendingTextChanged = e;

        // 文件系统校验会访问磁盘，连续输入时合并执行
        if (NeedsDeferredValidation())
        {
            _validateTimer.Stop();
            _validateTimer.Start();
            return;
        }

        Validate();
    }

    private bool NeedsDeferredValidation()
    {
        if (TextValidator is { } validate
            && (validate == FileNameValidator.GetFirstError
                || validate == FolderPathValidator.GetFirstError))
            return true;
        foreach (var rule in ValidateRules)
            if (rule is FileSystemValidator)
                return true;
        return false;
    }

    private void UpdateHintText()
    {
        PlaceholderText = HintText;
    }

    private string GetValidateResult()
    {
        var text = Text ?? string.Empty;

        // 额外校验器优先
        if (TextValidator?.Invoke(text) is { Length: > 0 } error) return error;

        // 执行输入验证：首个失败的规则即返回，不再被后续规则覆盖
        foreach (var rule in ValidateRules)
        {
            var result = rule.Validate(text);
            if (!result.IsValid) return result.Errors[0].ErrorMessage;
        }

        return string.Empty;
    }

    private void UpdateErrorLayer(bool animate)
    {
        var shouldShow = ShowValidateResult && !_isValidated && _isTextChangedFromUser;
        Classes.Set("invalid", shouldShow);

        if (_errorText is null)
            return;

        if (shouldShow)
            ShowErrorLayer(animate);
        else
            HideErrorLayer(animate);
    }

    private void ShowErrorLayer(bool animate)
    {
        if (_errorText is not { } errorText)
            return;

        if (_isErrorVisible) return;

        _isErrorVisible = true;
        var startHeight = errorText.IsVisible ? errorText.Bounds.Height : 0d;
        errorText.IsVisible = true;
        errorText.Height = double.NaN;

        if (!animate || !InputAnimation.CanAnimate(this))
        {
            AnimationService.CancelAnimationByName(ErrorLayerKey);
            errorText.Opacity = 1d;
            return;
        }

        errorText.Measure(new Size(Bounds.Width, double.PositiveInfinity));
        var targetHeight = errorText.DesiredSize.Height
            - errorText.Margin.Top
            - errorText.Margin.Bottom;
        errorText.Height = startHeight;
        AnimationService.Run(
            new List<IAnimation>
            {
                new OpacityAnimation(
                    errorText,
                    1d - errorText.Opacity,
                    AnimationTimeOfValidate),
                new HeightAnimation(
                    errorText,
                    targetHeight - startHeight,
                    AnimationTimeOfValidate,
                    ease: new CubicEaseOut()),
                new ActionAnimation(() => errorText.Height = double.NaN, true)
            },
            ErrorLayerKey);
    }

    private void HideErrorLayer(bool animate)
    {
        if (_errorText is not { } errorText)
            return;

        if (!_isErrorVisible)
        {
            if (!animate || !InputAnimation.CanAnimate(this))
            {
                AnimationService.CancelAnimationByName(ErrorLayerKey);
                errorText.IsVisible = false;
                errorText.Opacity = 0d;
                errorText.Height = 0d;
            }

            return;
        }

        _isErrorVisible = false;

        if (!animate || !InputAnimation.CanAnimate(this))
        {
            AnimationService.CancelAnimationByName(ErrorLayerKey);
            errorText.IsVisible = false;
            errorText.Opacity = 0d;
            errorText.Height = 0d;
            return;
        }

        AnimationService.Run(
            new List<IAnimation>
            {
                new OpacityAnimation(errorText, -errorText.Opacity, AnimationTimeOfValidate),
                new HeightAnimation(
                    errorText,
                    -errorText.Bounds.Height,
                    AnimationTimeOfValidate,
                    ease: new CubicEaseOut()),
                new ActionAnimation(() => errorText.IsVisible = false, true)
            },
            ErrorLayerKey);
    }

    // 颜色

    private void RefreshColor(bool animate = true)
    {
        try
        {
            IBrush borderFallback;
            IBrush backgroundFallback;
            string borderKey;
            string? backgroundKey = null;
            Color? backgroundLiteral = null;
            var transparentBackground = false;
            int time;

            if (!IsEffectivelyEnabled)
            {
                borderKey = InputTheme.DisabledBorderKey;
                borderFallback = InputTheme.TextSecondary(this);
                backgroundKey = InputTheme.DisabledBackgroundKey;
                backgroundFallback = InputTheme.DisabledBackground(this);
                time = AnimationTimeOfDisabled;
            }
            else if (IsValidated || !_isTextChangedFromUser)
            {
                if (IsFocused)
                {
                    borderKey = InputTheme.AccentKey;
                    borderFallback = InputTheme.Accent(this);
                    backgroundKey = InputTheme.AccentLightKey;
                    backgroundFallback = InputTheme.AccentLight(this);
                    time = AnimationTimeOfFocus;
                }
                else if (IsPointerOver)
                {
                    borderKey = InputTheme.AccentHoverKey;
                    borderFallback = InputTheme.AccentHover(this);
                    backgroundKey = InputTheme.AccentLightKey;
                    backgroundFallback = InputTheme.AccentLight(this);
                    time = AnimationTimeOfMouseIn;
                }
                else
                {
                    borderKey = InputTheme.IdleBorderKey;
                    borderFallback = InputTheme.IdleBorder(this);
                    backgroundKey = InputTheme.IdleBackgroundKey;
                    backgroundFallback = InputTheme.IdleBackground(this);
                    time = AnimationTimeOfMouseOut;
                }
            }
            else
            {
                borderKey = InputTheme.ErrorKey;
                borderFallback = InputTheme.Error(this);
                backgroundFallback = InputTheme.ErrorBackground(this);
                backgroundLiteral = ToColor(backgroundFallback);
                time = AnimationTimeOfError;
            }

            if (!HasBackground)
            {
                backgroundKey = null;
                transparentBackground = true;
                time = AnimationTimeOfError;
            }

            InputAnimation.Color(
                this,
                BorderBrushProperty,
                borderKey,
                borderFallback,
                time,
                BorderColorKey,
                animate);

            if (transparentBackground)
                InputAnimation.ColorLiteral(
                    this,
                    BackgroundProperty,
                    Colors.Transparent,
                    time,
                    BackgroundColorKey,
                    animate);
            else if (backgroundLiteral is { } literal)
                InputAnimation.ColorLiteral(
                    this,
                    BackgroundProperty,
                    literal,
                    time,
                    BackgroundColorKey,
                    animate);
            else if (backgroundKey is not null)
                InputAnimation.Color(
                    this,
                    BackgroundProperty,
                    backgroundKey,
                    backgroundFallback,
                    time,
                    BackgroundColorKey,
                    animate);

            ContainerTheme.BindDynamic(this, SelectionBrushProperty, "ColorBrushTextBoxSelection");
        }
        catch (Exception ex)
        {
            InputTheme.LogDebug(ex, "文本框颜色改变出错");
        }
    }

    private static Color ToColor(IBrush? brush)
    {
        return brush is ISolidColorBrush solid ? solid.Color : Colors.Transparent;
    }

    private void RefreshTextColor(bool animate = true)
    {
        var key = IsEffectivelyEnabled ? InputTheme.TextKey : InputTheme.DisabledTextKey;
        var fallback = InputTheme.Brush(
            this,
            key,
            IsEffectivelyEnabled ? Brushes.Black : Brushes.Gray);
        InputAnimation.Color(
            this,
            ForegroundProperty,
            key,
            fallback,
            AnimationTimeOfDisabled,
            TextColorKey,
            animate && !string.IsNullOrEmpty(Text));
    }

    private void StopAnimations()
    {
        InputAnimation.Stop(BorderColorKey, BackgroundColorKey, TextColorKey, ErrorLayerKey);
    }

    /// <summary>
    ///     在按下回车时触发自定义事件。
    /// </summary>
    protected override void OnKeyUp(KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
            CustomEventService.Raise(this);
        base.OnKeyUp(e);
    }

    // 属性变更处理

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);

        if (change.Property == ValidateResultProperty)
        {
            SetAndRaise(
                IsValidatedProperty,
                ref _isValidated,
                string.IsNullOrEmpty(change.NewValue as string));
            RefreshTextColor();
        }
        else if (change.Property == HintTextProperty)
        {
            UpdateHintText();
        }
        else if (change.Property == IsEffectivelyEnabledProperty)
        {
            RefreshColor();
            RefreshTextColor();
        }
    }

    // 主题

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        ActualThemeVariantChanged += OnActualThemeVariantChanged;
        RefreshColor(false);
        RefreshTextColor(false);
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        ActualThemeVariantChanged -= OnActualThemeVariantChanged;
        StopAnimations();
        base.OnDetachedFromVisualTree(e);
    }

    private void OnActualThemeVariantChanged(object? sender, EventArgs e)
    {
        RefreshColor(false);
        RefreshTextColor(false);
    }

    private enum ValidateState
    {
        NotInited,
        Success,
        FailedButTextNotChanged,
        FailedAndShowDetail
    }
}