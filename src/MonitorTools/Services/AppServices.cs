namespace MonitorTools.Services;

/// <summary>Kullanıcıya soru soran / bilgi veren pencereler (test ve CLI için soyutlanmış).</summary>
public interface IDialogs
{
    bool Confirm(string title, string message, string? confirmText = null, bool danger = false);

    /// <summary>Ekran değişikliğinden sonra geri sayımlı "korunsun mu?" penceresi.</summary>
    bool KeepDisplayChange(string message);

    string? Prompt(string title, string label, string initial = "");

    void Info(string title, string message);

    string? SaveFile(string defaultName, string filter);
}

/// <summary>Görünüm modellerine verilen ortak servisler.</summary>
public sealed class AppServices(MonitorService monitors, SettingsService settings, IDialogs dialogs)
{
    public MonitorService Monitors { get; } = monitors;

    public SettingsService Settings { get; } = settings;

    public IDialogs Dialogs { get; } = dialogs;

    public VcpCache Cache { get; } = new();
}

/// <summary>
/// Uygulamanın kendi yaptığı ekran değişiklikleri sürerken (mod, yön, birincil…) otomatik
/// yeniden taramayı bastırır; yoksa onay penceresi açıkken kartlar yeniden kurulurdu.
/// </summary>
public static class DisplayGuard
{
    private static int _count;

    public static bool IsBusy => Volatile.Read(ref _count) > 0
                                 || DateTime.UtcNow - LastChange < TimeSpan.FromSeconds(3);

    public static DateTime LastChange { get; private set; } = DateTime.MinValue;

    public static IDisposable Enter()
    {
        Interlocked.Increment(ref _count);
        return new Scope();
    }

    private sealed class Scope : IDisposable
    {
        private bool _disposed;

        public void Dispose()
        {
            if (_disposed)
                return;
            _disposed = true;
            LastChange = DateTime.UtcNow;
            Interlocked.Decrement(ref _count);
        }
    }
}
