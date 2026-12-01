using System.Globalization;
using System.Windows.Threading;
using MonitorTools.Models;

namespace MonitorTools.Services;

/// <summary>
/// Saat ya da gün doğumu / batımına bağlı kuralları zamanı gelince çalıştırır
/// (parlaklık ve/veya profil). 30 saniyede bir kontrol eder.
/// </summary>
public sealed class SchedulerService : IDisposable
{
    private readonly SettingsService _settings;
    private readonly Func<ScheduleRule, Task> _run;
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(30) };
    private DateTime _lastCheck = DateTime.Now;

    public SchedulerService(SettingsService settings, Func<ScheduleRule, Task> run)
    {
        _settings = settings;
        _run = run;
        _timer.Tick += async (_, _) => await TickAsync();
        _timer.Start();
    }

    /// <summary>Kuralın verilen gündeki tetiklenme zamanı (gün doğumu yoksa null).</summary>
    public static DateTime? GetTriggerTime(ScheduleRule rule, DateOnly date, double latitude, double longitude)
    {
        DateTime? baseTime = rule.Trigger switch
        {
            ScheduleTrigger.Sunrise => SunCalculator.Calculate(date, latitude, longitude).Sunrise,
            ScheduleTrigger.Sunset => SunCalculator.Calculate(date, latitude, longitude).Sunset,
            _ => TimeOnly.TryParseExact(rule.Time, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var time)
                ? date.ToDateTime(time)
                : null,
        };

        return rule.Trigger == ScheduleTrigger.Time ? baseTime : baseTime?.AddMinutes(rule.OffsetMinutes);
    }

    /// <summary>Şu ana en yakın geçmiş kural (açılışta "şimdiki dönemi uygula" için).</summary>
    public ScheduleRule? GetCurrentRule(DateTime now)
    {
        var s = _settings.Current;
        return s.Schedule
            .Where(r => r.Enabled)
            .SelectMany(r => new[] { DateOnly.FromDateTime(now), DateOnly.FromDateTime(now).AddDays(-1) }
                .Select(d => (Rule: r, Time: GetTriggerTime(r, d, s.Latitude, s.Longitude))))
            .Where(x => x.Time is { } t && t <= now)
            .OrderByDescending(x => x.Time)
            .Select(x => x.Rule)
            .FirstOrDefault();
    }

    public async Task ApplyCurrentAsync()
    {
        if (_settings.Current.ScheduleEnabled && GetCurrentRule(DateTime.Now) is { } rule)
            await _run(rule);
    }

    private async Task TickAsync()
    {
        var now = DateTime.Now;
        var from = _lastCheck;
        _lastCheck = now;

        var s = _settings.Current;
        if (!s.ScheduleEnabled)
            return;

        // Uyku/ara sonrası büyük boşluklarda yalnızca son kural çalışsın.
        if (now - from > TimeSpan.FromMinutes(10))
        {
            await ApplyCurrentAsync();
            return;
        }

        foreach (var rule in s.Schedule.Where(r => r.Enabled).ToArray())
        {
            if (GetTriggerTime(rule, DateOnly.FromDateTime(now), s.Latitude, s.Longitude) is { } at && at > from && at <= now)
                await _run(rule);
        }
    }

    public void Dispose() => _timer.Stop();
}
