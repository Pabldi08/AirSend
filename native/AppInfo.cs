using System;
using System.Reflection;
using System.Runtime.InteropServices;

namespace AirSend;

internal static class AppInfo
{
    private const int NoPackage = 15700;

    internal static string Version { get; } = Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "";

    /// <summary>True for the MSIX package, which the Microsoft Store updates.</summary>
    internal static bool IsPackaged { get; } = HasPackageIdentity();

    private static bool HasPackageIdentity()
    {
        var length = 0u;
        return GetCurrentPackageFullName(ref length, IntPtr.Zero) != NoPackage;
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetCurrentPackageFullName(ref uint length, IntPtr name);
}
