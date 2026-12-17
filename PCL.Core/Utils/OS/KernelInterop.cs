using System;
using System.ComponentModel;
using System.Runtime.InteropServices;

namespace PCL.Core.Utils.OS;

public static partial class KernelInterop
{

    private static void _ThrowLastWin32Error(int? errorCode = null)
    {
        throw new Win32Exception(errorCode ?? Marshal.GetLastWin32Error());
    }

    /// <summary>
    ///     获取指定命名管道当前连接的客户端进程 ID
    /// </summary>
    /// <param name="pipeHandle">命名管道句柄</param>
    /// <returns>获取到的进程 ID</returns>
    public static uint GetNamedPipeClientProcessId(IntPtr pipeHandle)
    {
        if (!_GetNamedPipeClientProcessId(pipeHandle, out var clientProcessId))
            _ThrowLastWin32Error();
        return clientProcessId;
    }

    /// <summary>
    ///     获取系统可用物理内存 (<c>ullAvailPhys</c>) 的字节数
    /// </summary>
    public static ulong GetAvailablePhysicalMemoryBytes()
    {
        return GetPhysicalMemoryBytes().Available;
    }

    /// <summary>
    ///     获取系统可用物理内存 (<c>ullAvailPhys</c>) 和总物理内存 (<c>ullTotalPhys</c>) 的字节数
    /// </summary>
    public static (ulong Total, ulong Available) GetPhysicalMemoryBytes()
    {
        var status = CreateStatus();
        if (!GlobalMemoryStatusEx(ref status)) _ThrowLastWin32Error();
        return (status.ullTotalPhys, status.ullAvailPhys);
    }

    /// <summary>
    ///     获取以百分比表示的系统内存占用 (范围 0.0 ~ 100.0)
    /// </summary>
    public static double GetMemoryLoadPercent()
    {
        var status = CreateStatus();
        if (!GlobalMemoryStatusEx(ref status)) _ThrowLastWin32Error();
        return status.dwMemoryLoad;
    }

    /// <summary>
    ///     为当前进程新建终端窗口。若进程已拥有终端窗口，该方法将无任何作用。
    /// </summary>
    public static void AllocateConsole()
    {
        if (_AllocConsole()) return;
        var lastError = Marshal.GetLastWin32Error();
        if (lastError != ERROR_ACCESS_DENIED) _ThrowLastWin32Error(lastError);
    }

    // ReSharper disable InconsistentNaming, UnusedMember.Local

    [LibraryImport("kernel32.dll", EntryPoint = "GetNamedPipeClientProcessId", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool _GetNamedPipeClientProcessId(
        IntPtr pipeHandle,
        out uint clientProcessId);

    private static MEMORYSTATUSEX CreateStatus()
    {
        return new MEMORYSTATUSEX
        {
            dwLength = (uint)Marshal.SizeOf<MEMORYSTATUSEX>()
        };
    }

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX lpBuffer);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct MEMORYSTATUSEX
    {
        public uint dwLength;
        public uint dwMemoryLoad;
        public ulong ullTotalPhys;
        public ulong ullAvailPhys;
        public ulong ullTotalPageFile;
        public ulong ullAvailPageFile;
        public ulong ullTotalVirtual;
        public ulong ullAvailVirtual;
        public ulong ullAvailExtendedVirtual;
    }

    private const int ERROR_ACCESS_DENIED = 5;

    [LibraryImport("kernel32.dll", EntryPoint = "AllocConsole")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool _AllocConsole();

    [LibraryImport("kernel32.dll")]
    internal static partial uint GetACP();

    // ReSharper restore InconsistentNaming, UnusedMember.Local
}