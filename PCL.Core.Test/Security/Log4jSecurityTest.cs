using System;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace PCL.Core.Test.Security;

/// <summary>
/// 旧版本 Log4j2 检测与缓解开关的单元测试。
/// </summary>
[TestClass]
public class Log4jSecurityTest
{
    private static readonly DateTime VulnerableRangeStart = new(2013, 9, 26);
    private static readonly DateTime VulnerableRangeEnd = new(2021, 6, 8);
    private static readonly DateTime LegacyLayoutBoundary = new(2017, 4, 12);

    [TestMethod]
    public void IsVulnerableShouldPreferDeclaredLog4jVersion()
    {
        var insideRange = new DateTime(2015, 6, 1);

        Assert.IsTrue(Log4jSecurity.IsVulnerable("2.8.1", insideRange));
        Assert.IsTrue(Log4jSecurity.IsVulnerable("2.9.9", insideRange));
        Assert.IsTrue(Log4jSecurity.IsVulnerable("2.9", insideRange));
        Assert.IsFalse(Log4jSecurity.IsVulnerable("2.10.0", insideRange));
        Assert.IsFalse(Log4jSecurity.IsVulnerable("2.10", insideRange));
        Assert.IsFalse(Log4jSecurity.IsVulnerable("2.14.1", insideRange));
        Assert.IsFalse(Log4jSecurity.IsVulnerable("2.17.1", insideRange));

        // 声明优先于发布时间：旧发布时间但声明为已修复版本，不算受影响
        Assert.IsFalse(Log4jSecurity.IsVulnerable("2.17.1", new DateTime(2013, 9, 26)));
    }

    [TestMethod]
    public void IsVulnerableShouldFallBackToReleaseTimeWhenVersionMissingOrInvalid()
    {
        foreach (var declared in new[] { null, "", "not-a-version" })
        {
            Assert.IsFalse(
                Log4jSecurity.IsVulnerable(declared, VulnerableRangeStart.AddTicks(-1)),
                "13w39a 之前不受 Log4Shell 影响");
            Assert.IsTrue(
                Log4jSecurity.IsVulnerable(declared, VulnerableRangeStart),
                "13w39a / 1.7.2 起进入受影响区间");
            Assert.IsTrue(
                Log4jSecurity.IsVulnerable(declared, new DateTime(2016, 12, 1)));
            Assert.IsTrue(
                Log4jSecurity.IsVulnerable(declared, VulnerableRangeEnd.AddTicks(-1)),
                "1.17-pre1 之前仍在受影响区间");
            Assert.IsFalse(
                Log4jSecurity.IsVulnerable(declared, VulnerableRangeEnd),
                "1.17-pre1 起改用可缓解版本，区间右端不含边界");
            Assert.IsFalse(
                Log4jSecurity.IsVulnerable(declared, new DateTime(2024, 1, 1)));
        }
    }

    [TestMethod]
    public void CanMitigateShouldRequireAllSwitchesAllowingInjection()
    {
        Assert.IsTrue(Log4jSecurity.CanMitigate(true, false, false, false, false));

        Assert.IsFalse(Log4jSecurity.CanMitigate(false, false, false, false, false), "版本不受影响不注入");
        Assert.IsFalse(Log4jSecurity.CanMitigate(true, true, false, false, false), "全局开关关闭时不注入");
        Assert.IsFalse(Log4jSecurity.CanMitigate(true, false, true, false, false), "实例开关关闭时不注入");
        Assert.IsFalse(Log4jSecurity.CanMitigate(true, false, false, true, false), "启用调试配置时不注入");
        Assert.IsFalse(Log4jSecurity.CanMitigate(true, false, false, false, true), "实例自带 log4j2.xml 时不覆盖");
    }

    [TestMethod]
    public void NeedsLegacyLayoutConfigShouldSwitchAt17w15a()
    {
        Assert.IsTrue(
            Log4jSecurity.NeedsLegacyLayoutConfig(LegacyLayoutBoundary.AddTicks(-1)),
            "17w15a 之前使用 XMLLayout 版配置");
        Assert.IsFalse(
            Log4jSecurity.NeedsLegacyLayoutConfig(LegacyLayoutBoundary),
            "17w15a 起使用 LegacyXMLLayout 版配置");
        Assert.IsTrue(Log4jSecurity.NeedsLegacyLayoutConfig(new DateTime(2014, 7, 30)));
        Assert.IsFalse(Log4jSecurity.NeedsLegacyLayoutConfig(new DateTime(2020, 6, 15)));
    }
}
