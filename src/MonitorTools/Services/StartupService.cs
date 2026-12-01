using Microsoft.Win32;

namespace MonitorTools.Services;

/// <summary>Windows ile başlatma: HKCU\...\Run kaydı (yönetici izni gerektirmez).</summary>
public static class StartupService
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "MonitorTools";

    public static bool IsEnabled()
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKey);
        return key?.GetValue(ValueName) is string value
               && value.Contains(AppInfo.ExecutablePath, StringComparison.OrdinalIgnoreCase);
    }

    public static void SetEnabled(bool enabled)
    {
        using var key = Registry.CurrentUser.CreateSubKey(RunKey);
        if (enabled)
            key.SetValue(ValueName, $"\"{AppInfo.ExecutablePath}\" --tray");
        else if (key.GetValue(ValueName) is not null)
            key.DeleteValue(ValueName);
    }
}
