using Microsoft.Win32;
using System.Reflection;

namespace WinFinder;

/// <summary>
/// Trägt Win-Finder in den Windows-Autostart ein / aus.
/// </summary>
public static class AutostartManager
{
    private const string RegKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run";
    private const string AppName = "WinFinder";

    public static void Enable()
    {
        try
        {
            var path = Environment.ProcessPath ?? Assembly.GetExecutingAssembly().Location;
            using var key = Registry.CurrentUser.OpenSubKey(RegKey, writable: true);
            key?.SetValue(AppName, $"\"{path}\"");
        }
        catch { /* Autostart optional */ }
    }

    public static void Disable()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RegKey, writable: true);
            key?.DeleteValue(AppName, throwOnMissingValue: false);
        }
        catch { }
    }
}
