using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using PCL.Core.App.Localization;
using PCL.UI.Controls;

namespace PCL.Views.Pages.Launch;

/// <summary>启动页右栏主页的“你知道吗”卡片：标题、右上角刷新按钮与随机提示文本。</summary>
public sealed class LaunchTriviaCard : MyCard
{
    private const double HintFontSize = 13.5d;

    private readonly TextBlock _body;

    public LaunchTriviaCard()
    {
        Margin = new Thickness(0, 0, 0, 15);
        LocalizedText.Bind(this, TitleProperty, () => Lang.Text("Launch.Status.Trivia"));

        var refreshButton = new MyIconButton
        {
            Width = 22,
            Height = 22,
            Margin = new Thickness(9),
            SvgIcon = "lucide/refresh-cw",
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Top
        };
        refreshButton.SetLocalizedValue(ToolTip.TipProperty, "Common.Action.Refresh");
        refreshButton.Click += (_, _) => RefreshText();

        _body = new TextBlock
        {
            Margin = new Thickness(25, 38, 23, 15),
            FontSize = HintFontSize,
            IsHitTestVisible = false,
            TextWrapping = TextWrapping.Wrap,
            Text = TriviaHints.GetRandomText()
        };

        // 主题切换会替换资源里的画刷实例，必须动态引用，否则颜色停留在创建时的取值。
        ContainerTheme.BindDynamic(_body, TextBlock.ForegroundProperty, "ColorBrush1");

        Children.Add(refreshButton);
        Children.Add(_body);
    }

    public string HintText
    {
        get => _body.Text ?? string.Empty;
        set => _body.Text = value;
    }

    public void RefreshText()
    {
        _body.Text = TriviaHints.GetRandomText();
    }
}
