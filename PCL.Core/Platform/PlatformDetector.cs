using System;

namespace PCL.Core.Platform;

/// <summary>运行时平台检查入口：仅支持 Windows。</summary>
public static class PlatformDetector
{
    /// <summary>确认当前操作系统受支持。</summary>
    /// <exception cref="PlatformNotSupportedException">当前操作系统不是 Windows。</exception>
    public static void EnsureSupported()
    {
        if (!OperatingSystem.IsWindows())
            throw new PlatformNotSupportedException("PCL CE 仅支持 Windows。");
    }
}
