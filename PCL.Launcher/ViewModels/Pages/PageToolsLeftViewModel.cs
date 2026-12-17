using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PCL.Core.App;
using PCL.Core.ViewModel;
using PCL.Navigation;
using PCL.Views.Shell;

namespace PCL;

/// <summary>工具页面左侧导航栏的视图模型。</summary>
public partial class PageToolsLeftViewModel : ViewModelBase
{
    [ObservableProperty]
    public partial SubPageId SelectedPage { get; set; } = SubPageIds.ToolsTest;

    /// <summary>请求页面重新选中工具页并刷新其内容。</summary>
    public event Action? RefreshRequested;

    public void Select(SubPageId subPage)
    {
        SelectedPage = subPage;
    }

    [RelayCommand]
    public void Refresh()
    {
        Select(SubPageIds.ToolsTest);
        RefreshRequested?.Invoke();
    }
}
