using Microsoft.Extensions.DependencyInjection;
using PCL.Core.Platform;

namespace PCL.Core.UI;

/// <summary>Avalonia UI 服务注册。</summary>
public static class AvaloniaUiServiceRegistration
{
    public static IServiceCollection AddAvaloniaUi(this IServiceCollection services)
    {
        services.AddSingleton<IUiDispatcher, AvaloniaUiDispatcher>();
        services.AddSingleton<IClipboardService, ClipboardService>();
        services.AddSingleton<IFileDialogService, FileDialogService>();
        services.AddSingleton<IResourceStore, ResourceStore>();
        services.AddSingleton<ILocalizationBackend>(provider =>
            new LocalizationBackend(provider.GetRequiredService<IUiDispatcher>()));
        services.AddSingleton<IThemeBackend, ThemeBackend>();
        services.AddSingleton<ISystemThemeProvider, SystemThemeProvider>();
        services.AddSingleton<ISystemNotificationService, WindowsNotificationService>();
        return services;
    }
}
