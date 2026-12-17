using System.Runtime.InteropServices;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using PCL.Core.Platform;
using PCL.Platform;

namespace PCL.Core.Test.Platform;

[TestClass]
public sealed class PlatformServiceRegistrationTest
{
    [TestMethod]
    public void PlatformServicesResolveFromContainer()
    {
        using var provider = new ServiceCollection()
            .AddPlatformServices()
            .BuildServiceProvider();

        Assert.IsNotNull(provider.GetRequiredService<IPlatformPathService>());
        Assert.IsNotNull(provider.GetRequiredService<ILaunchScriptService>());
        Assert.IsNotNull(provider.GetRequiredService<IShellCommandService>());
        Assert.IsNotNull(provider.GetRequiredService<IProcessEnvironmentService>());
        Assert.IsNotNull(provider.GetRequiredService<IMinecraftPlatformRules>());
        Assert.IsNotNull(provider.GetRequiredService<IJavaPlatformInfo>());
        Assert.IsNotNull(provider.GetRequiredService<IRecycleBinService>());
        Assert.IsNotNull(provider.GetRequiredService<IRuntimeEnvironmentService>());
        Assert.IsNotNull(provider.GetRequiredService<IExternalCommandRunner>());
        Assert.IsNotNull(provider.GetRequiredService<IElevationService>());
        Assert.IsNotNull(provider.GetRequiredService<IProcessLauncher>());
        Assert.IsNotNull(provider.GetRequiredService<IGpuPreferenceService>());
        Assert.IsNotNull(provider.GetRequiredService<ISystemProxyProvider>());
    }

    [TestMethod]
    public void WindowsMinecraftRulesUseWindowsClassifiers()
    {
        var rules = new WindowsMinecraftPlatformRules();

        Assert.AreSequenceEqual(
            [
                "natives-windows",
                "natives-windows-64",
                "natives-windows-x86"
            ],
            [.. rules.GetNativeClassifierNames(Architecture.X64)]);
    }
}
