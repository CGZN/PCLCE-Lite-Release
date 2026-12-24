using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using PCL.Core.App.Localization;
using PCL.Core.Platform;
using PCL.Platform;

namespace PCL.Core.Test;

[TestClass]
public sealed class LaunchFontsTest
{
    [TestMethod]
    public void WindowsFallbackShouldRespectUiLanguage()
    {
        using var services = new ServiceCollection()
            .AddPlatformServices()
            .BuildServiceProvider();
        var provider = services.GetRequiredService<IPlatformFontProvider>();

        Assert.AreEqual("Segoe UI", First(LocalizationFontProfile.English));
        Assert.AreEqual("Microsoft YaHei UI", First(LocalizationFontProfile.SimplifiedChinese));
        Assert.AreEqual("Microsoft JhengHei UI", First(LocalizationFontProfile.TraditionalChinese));
        Assert.AreEqual("Yu Gothic UI", First(LocalizationFontProfile.Japanese));
        Assert.AreEqual("Malgun Gothic", First(LocalizationFontProfile.Korean));
        return;

        string First(LocalizationFontProfile profile)
        {
            return provider.GetFallbackFamilies(profile)[0];
        }
    }
}
