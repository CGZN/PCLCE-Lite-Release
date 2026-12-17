using PCL.Core.Platform;

namespace PCL.Platform;

/// <summary>组装平台模块；当前仅包含 Windows 实现。</summary>
public static class PlatformModuleFactory
{
    public static PlatformModule Create()
    {
        return new PlatformModule();
    }
}
