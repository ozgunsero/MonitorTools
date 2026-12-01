using System.Windows;
using System.Windows.Interop;
using Microsoft.Win32;
using MonitorTools.Models;
using MonitorTools.Native;

namespace MonitorTools.Services;

/// <summary>
/// Koyu / açık tema. Renkler Themes/Colors.*.xaml sözlüklerindedir; kontroller bunlara
/// DynamicResource ile bağlandığı için tema çalışma anında değişir.
/// "Sistem" seçiliyse Windows uygulama teması izlenir.
/// </summary>
public static class ThemeManager
{
    private static readonly Uri DarkUri = new("pack://application:,,,/MonitorTools;component/Themes/Colors.Dark.xaml");
    private static readonly Uri LightUri = new("pack://application:,,,/MonitorTools;component/Themes/Colors.Light.xaml");

    private static bool IsColorDictionary(ResourceDictionary d) =>
        d.Source?.OriginalString is { } s
        && (s.EndsWith("Colors.Dark.xaml", StringComparison.OrdinalIgnoreCase) || s.EndsWith("Colors.Light.xaml", StringComparison.OrdinalIgnoreCase));

    private static AppTheme _mode = AppTheme.System;
    private static bool _listening;

    public static bool IsDark { get; private set; } = true;

    public static event Action? ThemeChanged;

    public static void Apply(AppTheme mode)
    {
        _mode = mode;
        if (!_listening)
        {
            SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;
            _listening = true;
        }

        Refresh();
    }

    private static void OnUserPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
    {
        if (_mode == AppTheme.System && e.Category is UserPreferenceCategory.General or UserPreferenceCategory.Color)
            Application.Current?.Dispatcher.BeginInvoke(Refresh);
    }

    private static void Refresh()
    {
        var dark = _mode switch
        {
            AppTheme.Dark => true,
            AppTheme.Light => false,
            _ => !SystemUsesLightTheme(),
        };

        var resources = Application.Current?.Resources;
        if (resources is null)
            return;

        var dictionaries = resources.MergedDictionaries;
        var current = dictionaries.FirstOrDefault(IsColorDictionary);
        var target = dark ? DarkUri : LightUri;
        var targetName = dark ? "Colors.Dark.xaml" : "Colors.Light.xaml";
        if (current?.Source?.OriginalString.EndsWith(targetName, StringComparison.OrdinalIgnoreCase) != true)
        {
            var replacement = new ResourceDictionary { Source = target };
            if (current is null)
                dictionaries.Insert(0, replacement);
            else
                dictionaries[dictionaries.IndexOf(current)] = replacement;
        }

        IsDark = dark;
        foreach (Window window in Application.Current!.Windows)
            ApplyTitleBar(window);

        ThemeChanged?.Invoke();
    }

    /// <summary>Başlık çubuğunu temaya uydurur (Windows 10 20H1+ / 11).</summary>
    public static void ApplyTitleBar(Window window)
    {
        var hwnd = new WindowInteropHelper(window).Handle;
        if (hwnd == IntPtr.Zero)
            return;

        var enabled = IsDark ? 1 : 0;
        _ = NativeMethods.DwmSetWindowAttribute(hwnd, NativeMethods.DWMWA_USE_IMMERSIVE_DARK_MODE, ref enabled, sizeof(int));
    }

    private static bool SystemUsesLightTheme()
    {
        using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
        return key?.GetValue("AppsUseLightTheme") is int value && value != 0;
    }
}
