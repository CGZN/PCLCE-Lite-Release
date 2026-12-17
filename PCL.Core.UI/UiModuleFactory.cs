using PCL.Core.Platform;

namespace PCL.Core.UI;

/// <summary>创建 UI 服务门面；具体服务由组合根注册到 DI。</summary>
public static class UiModuleFactory
{
    public static UiModule Create()
    {
        return new UiModule();
    }
}
