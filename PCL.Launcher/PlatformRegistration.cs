using PCL.Core.Platform;
using PCL.Core.UI;
using PCL.Platform;

namespace PCL;

/// <summary>组装平台服务并初始化应用运行时。</summary>
public static class PlatformRegistration
{
    public static ApplicationServices Register()
    {
        PlatformDetector.EnsureSupported();
        var services = new ApplicationServices
        {
            Platform = PlatformModuleFactory.Create(),
            Ui = UiModuleFactory.Create()
        };

        ValidateRequiredServices(services);
        ApplicationRuntime.Initialize(services);
        return services;
    }

    public static void ValidateRequiredServices(ApplicationServices services)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(services.Platform);
        ArgumentNullException.ThrowIfNull(services.Ui);
    }
}
