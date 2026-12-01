using System.Diagnostics;
using System.Reflection;

namespace MonitorTools;

/// <summary>Sürüm ve yürütülebilir dosya bilgileri.</summary>
public static class AppInfo
{
    public static Version Version { get; } =
        Assembly.GetExecutingAssembly().GetName().Version is { } v ? new Version(v.Major, v.Minor, Math.Max(0, v.Build)) : new Version(0, 0, 0);

    public static string VersionText => $"{Version.Major}.{Version.Minor}.{Version.Build}";

    /// <summary>Çalışan .exe'nin tam yolu (tek dosyalık yayında da doğru).</summary>
    public static string ExecutablePath { get; } =
        Environment.ProcessPath ?? Process.GetCurrentProcess().MainModule?.FileName ?? "MonitorTools.exe";

    public const string RepositoryUrl = "https://github.com/ozgunsero/MonitorTools";
}
