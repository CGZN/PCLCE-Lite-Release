using System;
using System.Runtime.InteropServices;

namespace PCL.Core.Utils.WinRT;

public class HStringHelper
{
    public static unsafe HString ToHString(string? value)
    {
        if (value is null)
        {
            return new HString(IntPtr.Zero);
        }

        IntPtr handle;
        fixed (char* lpValue = value)
        {
            Marshal.ThrowExceptionForHR(
                WinRTInterop.WindowsCreateString((ushort*)lpValue, value.Length, &handle));
        }

        return new HString(handle);
    }

    public static void DeleteHString(HString value)
    {
        if (!value.IsNull)
            WinRTInterop.WindowsDeleteString(value);
    }
}