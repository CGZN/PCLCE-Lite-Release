using Microsoft.Extensions.DependencyInjection;
using PCL.Core.Platform;

namespace PCL.Platform;

/// <summary>注册 Windows 平台原生服务。</summary>
public static class PlatformServiceRegistration
{
    public static IServiceCollection AddPlatformServices(this IServiceCollection services)
    {
        services.AddSingleton<IExternalCommandRunner, ExternalCommandRunner>();
        services.AddSingleton<IElevationService, PlatformElevationService>();
        services.AddSingleton<IProcessLauncher, PlatformProcessLauncher>();
        services.AddSingleton<ISystemProxyProvider, WindowsSystemProxyProvider>();
        services.AddSingleton<IWindowInterop, WindowsWindowInterop>();
        services.AddSingleton<IShortcutService, WindowsShortcutService>();
        services.AddSingleton<IJavaPlatformInfo, WindowsJavaPlatformInfo>();
        services.AddSingleton<IProcessCleanupService, WindowsProcessCleanupService>();
        services.AddSingleton<IGpuPreferenceService, WindowsGpuPreferenceService>();
        services.AddSingleton<ISystemFacts, WindowsSystemFacts>();
        services.AddSingleton<IRuntimeEnvironmentService, WindowsRuntimeEnvironmentService>();
        services.AddSingleton<IHardwareInfo, WindowsHardwareInfo>();
        services.AddSingleton<IShellLauncher, WindowsShellLauncher>();
        services.AddSingleton<IRecycleBinService, WindowsRecycleBinService>();
        services.AddSingleton<IFatalDialogService, WindowsFatalDialogService>();
        services.AddSingleton<IKeyProtectorFactory, WindowsKeyProtectorFactory>();
        services.AddSingleton<IPlatformPathService, WindowsPlatformPathService>();
        services.AddSingleton<ILaunchScriptService, WindowsLaunchScriptService>();
        services.AddSingleton<IShellCommandService, WindowsShellCommandService>();
        services.AddSingleton<IProcessEnvironmentService, WindowsProcessEnvironmentService>();
        services.AddSingleton<IMinecraftPlatformRules, WindowsMinecraftPlatformRules>();
        services.AddSingleton<IPlatformFontProvider, WindowsFontProvider>();
        return services;
    }
}
