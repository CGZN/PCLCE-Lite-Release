using System.IO;
using PCL.Core.Platform;

namespace PCL.Core.Minecraft.Java;

/// <summary>Java 可执行文件布局：使用 java.exe / javaw.exe。</summary>
public static class JavaExecutableLayout
{
    public static string JavaExecutableName =>
        ApplicationRuntime.Current.Platform.Java.JavaExecutableName;

    public static string? JavawExecutableName =>
        ApplicationRuntime.Current.Platform.Java.JavawExecutableName;

    public static string GetJavaExePath(string javaFolder)
    {
        return Path.Combine(javaFolder, JavaExecutableName);
    }

    public static string? GetJavawExePath(string javaFolder)
    {
        return JavawExecutableName is { } javawName
            ? Path.Combine(javaFolder, javawName)
            : null;
    }
}