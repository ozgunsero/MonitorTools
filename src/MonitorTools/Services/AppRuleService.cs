using System.Diagnostics;
using System.Windows.Threading;
using MonitorTools.Models;

namespace MonitorTools.Services;

/// <summary>
/// Uygulamaya göre profil: listedeki bir işlem çalışmaya başlayınca profili uygular,
/// kapanınca önceki duruma döner. 3 saniyede bir yoklar.
/// </summary>
public sealed class AppRuleService : IDisposable
{
    private readonly SettingsService _settings;
    private readonly Func<string, Task> _applyProfile;
    private readonly Func<IReadOnlyList<MonitorState>> _capture;
    private readonly Func<IReadOnlyList<MonitorState>, Task> _restore;
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(3) };
    private AppRule? _active;
    private IReadOnlyList<MonitorState>? _saved;
    private bool _busy;

    public AppRuleService(
        SettingsService settings,
        Func<string, Task> applyProfile,
        Func<IReadOnlyList<MonitorState>> capture,
        Func<IReadOnlyList<MonitorState>, Task> restore)
    {
        _settings = settings;
        _applyProfile = applyProfile;
        _capture = capture;
        _restore = restore;
        _timer.Tick += async (_, _) => await TickAsync();
        _timer.Start();
    }

    /// <summary>Şu an etkin kuralın işlem adı (arayüzde gösterim için).</summary>
    public event Action<string?>? ActiveChanged;

    public static string NormalizeProcessName(string name)
    {
        name = name.Trim();
        return name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? name[..^4] : name;
    }

    private async Task TickAsync()
    {
        if (_busy)
            return;

        _busy = true;
        try
        {
            var s = _settings.Current;
            var match = s.AppRulesEnabled
                ? s.AppRules.FirstOrDefault(r => r.Enabled && !string.IsNullOrWhiteSpace(r.ProcessName) && IsRunning(r.ProcessName))
                : null;

            if (ReferenceEquals(match, _active))
                return;

            if (_active is not null && _saved is not null)
                await _restore(_saved);

            _active = match;
            _saved = null;
            if (match is not null)
            {
                _saved = _capture();
                await _applyProfile(match.Profile);
            }

            ActiveChanged?.Invoke(match?.ProcessName);
        }
        finally
        {
            _busy = false;
        }
    }

    private static bool IsRunning(string processName)
    {
        var processes = Process.GetProcessesByName(NormalizeProcessName(processName));
        foreach (var process in processes)
            process.Dispose();
        return processes.Length > 0;
    }

    public void Dispose() => _timer.Stop();
}
