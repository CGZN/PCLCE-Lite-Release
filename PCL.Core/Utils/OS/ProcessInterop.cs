using System;
using System.Diagnostics;
using System.IO;
using System.Management;
using System.Runtime.Versioning;
using System.Security;
using System.Security.Principal;
using PCL.Core.Logging;

namespace PCL.Core.Utils.OS;

public partial class ProcessInterop
{
    /// <summary>
    ///     检查当前程序是否以管理员权限运行。
    /// </summary>
    /// <returns>如果当前用户具有管理员权限，则返回 true；否则返回 false。</returns>
    public static bool IsAdmin()
    {
        return new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(
            WindowsBuiltInRole.Administrator);
    }

    /// <summary>
    ///     从本地可执行文件启动新的进程。
    /// </summary>
    /// <param name="path">可执行文件路径</param>
    /// <param name="arguments">程序参数</param>
    /// <param name="runAsAdmin">指定是否以管理员身份启动该进程</param>
    /// <returns>新的进程实例</returns>
    public static Process? Start(
        string path,
        string? arguments = null,
        bool runAsAdmin = false)
    {
        var psi = new ProcessStartInfo(path);
        if (arguments is not null) psi.Arguments = arguments;
        if (runAsAdmin)
        {
            psi.UseShellExecute = true;
            psi.Verb = "runas";
        }

        if (Directory.Exists(path))
            psi.UseShellExecute = true;

        return Process.Start(psi);
    }
}
