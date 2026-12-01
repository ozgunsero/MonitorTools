using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows.Input;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MonitorTools.Localization;
using MonitorTools.Models;
using MonitorTools.Services;

namespace MonitorTools.ViewModels;

/// <summary>Açılır listelerde enum değeri + yerelleştirilmiş ad.</summary>
public sealed record Option<T>(T Value, string Name)
{
    public override string ToString() => Name;
}

/// <summary>Zamanlama kuralı satırı (ayar modelini doğrudan düzenler).</summary>
public partial class ScheduleRuleViewModel : ObservableObject
{
    private readonly Action _changed;

    public ScheduleRuleViewModel(ScheduleRule model, Action changed)
    {
        Model = model;
        _changed = changed;
        _useBrightness = model.Brightness is not null;
        _brightness = model.Brightness ?? 50;
    }

    public ScheduleRule Model { get; }

    public bool Enabled
    {
        get => Model.Enabled;
        set { Model.Enabled = value; OnPropertyChanged(); _changed(); }
    }

    public ScheduleTrigger Trigger
    {
        get => Model.Trigger;
        set { Model.Trigger = value; OnPropertyChanged(); OnPropertyChanged(nameof(IsTime)); _changed(); }
    }

    public bool IsTime => Model.Trigger == ScheduleTrigger.Time;

    public string Time
    {
        get => Model.Time;
        set
        {
            if (TimeOnly.TryParseExact(value?.Trim(), ["HH:mm", "H:mm"], CultureInfo.InvariantCulture, DateTimeStyles.None, out var t))
            {
                Model.Time = t.ToString("HH:mm", CultureInfo.InvariantCulture);
                _changed();
            }

            OnPropertyChanged();
        }
    }

    public int OffsetMinutes
    {
        get => Model.OffsetMinutes;
        set { Model.OffsetMinutes = Math.Clamp(value, -240, 240); OnPropertyChanged(); _changed(); }
    }

    [ObservableProperty] private bool _useBrightness;
    [ObservableProperty] private int _brightness;

    partial void OnUseBrightnessChanged(bool value)
    {
        Model.Brightness = value ? Brightness : null;
        _changed();
    }

    partial void OnBrightnessChanged(int value)
    {
        if (UseBrightness)
        {
            Model.Brightness = value;
            _changed();
        }
    }

    /// <summary>Boş metin = profil yok.</summary>
    public string Profile
    {
        get => Model.Profile ?? string.Empty;
        set
        {
            // ComboBox, liste yenilenirken null gönderir; bu bir seçim değildir.
            if (value is null)
                return;
            Model.Profile = value.Length == 0 ? null : value;
            OnPropertyChanged();
            _changed();
        }
    }
}

public partial class AppRuleViewModel(AppRule model, Action changed) : ObservableObject
{
    public AppRule Model { get; } = model;

    public bool Enabled
    {
        get => Model.Enabled;
        set { Model.Enabled = value; OnPropertyChanged(); changed(); }
    }

    public string ProcessName
    {
        get => Model.ProcessName;
        set { Model.ProcessName = AppRuleService.NormalizeProcessName(value ?? string.Empty); OnPropertyChanged(); changed(); }
    }

    public string Profile
    {
        get => Model.Profile;
        set
        {
            if (value is null)
                return;
            Model.Profile = value;
            OnPropertyChanged();
            changed();
        }
    }
}

public partial class HotkeyViewModel(HotkeyBinding model, Action changed) : ObservableObject
{
    public HotkeyBinding Model { get; } = model;

    public string Gesture => HotkeyService.Describe(Model.Modifiers, Model.Key);

    public ModifierKeys Modifiers => Model.Modifiers;

    public Key Key => Model.Key;

    public void SetGesture(ModifierKeys modifiers, Key key)
    {
        Model.Modifiers = modifiers;
        Model.Key = key;
        OnPropertyChanged(nameof(Gesture));
        changed();
    }

    public bool Enabled
    {
        get => Model.Enabled;
        set { Model.Enabled = value; OnPropertyChanged(); changed(); }
    }

    public HotkeyAction Action
    {
        get => Model.Action;
        set
        {
            Model.Action = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(NeedsProfile));
            OnPropertyChanged(nameof(NeedsMonitor));
            changed();
        }
    }

    public bool NeedsProfile => Model.Action == HotkeyAction.ApplyProfile;

    public bool NeedsMonitor => Model.Action == HotkeyAction.NextInput;

    public string Argument
    {
        get => Model.Argument ?? string.Empty;
        set
        {
            if (value is null)
                return;
            Model.Argument = value;
            OnPropertyChanged();
            changed();
        }
    }

    /// <summary>Başka bir uygulama aynı kısayolu kullanıyorsa true.</summary>
    [ObservableProperty] private bool _isConflicting;
}

public partial class MainViewModel
{
    private SchedulerService? _scheduler;
    private AppRuleService? _appRules;

    public ObservableCollection<ScheduleRuleViewModel> ScheduleRules { get; } = [];

    public ObservableCollection<AppRuleViewModel> AppRules { get; } = [];

    public ObservableCollection<HotkeyViewModel> Hotkeys { get; } = [];

    public ObservableCollection<Option<ScheduleTrigger>> TriggerOptions { get; } = [];

    public ObservableCollection<Option<HotkeyAction>> HotkeyActionOptions { get; } = [];

    /// <summary>Profil seçimi: başta "profil yok" (boş) seçeneğiyle.</summary>
    public ObservableCollection<string> OptionalProfileNames { get; } = [];

    [ObservableProperty] private string _sunTimesText = string.Empty;
    [ObservableProperty] private string _activeAppRuleText = string.Empty;

    /// <summary>Kısayollar değişti; App yeniden kaydeder.</summary>
    public event Action? HotkeysChanged;

    public bool ScheduleEnabled
    {
        get => _app.Settings.Current.ScheduleEnabled;
        set { _app.Settings.Current.ScheduleEnabled = value; OnPropertyChanged(); _app.Settings.SaveSoon(); }
    }

    public bool AppRulesEnabled
    {
        get => _app.Settings.Current.AppRulesEnabled;
        set { _app.Settings.Current.AppRulesEnabled = value; OnPropertyChanged(); _app.Settings.SaveSoon(); }
    }

    public string Latitude
    {
        get => _app.Settings.Current.Latitude.ToString("0.###", CultureInfo.InvariantCulture);
        set
        {
            if (double.TryParse(value?.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var v) && v is >= -90 and <= 90)
            {
                _app.Settings.Current.Latitude = v;
                _app.Settings.SaveSoon();
                UpdateSunTimes();
            }

            OnPropertyChanged();
        }
    }

    public string Longitude
    {
        get => _app.Settings.Current.Longitude.ToString("0.###", CultureInfo.InvariantCulture);
        set
        {
            if (double.TryParse(value?.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var v) && v is >= -180 and <= 180)
            {
                _app.Settings.Current.Longitude = v;
                _app.Settings.SaveSoon();
                UpdateSunTimes();
            }

            OnPropertyChanged();
        }
    }

    private void InitializeAutomation()
    {
        ReloadAutomationLists();
        RefreshAutomationTexts();

        _scheduler = new SchedulerService(_app.Settings, RunScheduleRuleAsync);
        _appRules = new AppRuleService(
            _app.Settings,
            ApplyProfileByNameAsync,
            () => CaptureAll(includeInput: true, includeDisplay: true),
            RestoreStatesAsync);
        _appRules.ActiveChanged += name =>
            ActiveAppRuleText = name is null ? string.Empty : Loc.F("AppRuleActive", name);
    }

    private void ReloadAutomationLists()
    {
        var s = _app.Settings.Current;
        ScheduleRules.Clear();
        foreach (var rule in s.Schedule)
            ScheduleRules.Add(new ScheduleRuleViewModel(rule, _app.Settings.SaveSoon));

        AppRules.Clear();
        foreach (var rule in s.AppRules)
            AppRules.Add(new AppRuleViewModel(rule, _app.Settings.SaveSoon));

        Hotkeys.Clear();
        foreach (var hotkey in s.Hotkeys)
            Hotkeys.Add(new HotkeyViewModel(hotkey, OnHotkeyChanged));

        OptionalProfileNames.Clear();
        OptionalProfileNames.Add(string.Empty);
        foreach (var name in s.Profiles.Select(p => p.Name))
            OptionalProfileNames.Add(name);
    }

    private void RefreshAutomationTexts()
    {
        TriggerOptions.Clear();
        foreach (var trigger in Enum.GetValues<ScheduleTrigger>())
            TriggerOptions.Add(new Option<ScheduleTrigger>(trigger, Loc.T($"Trigger{trigger}")));

        HotkeyActionOptions.Clear();
        foreach (var action in Enum.GetValues<HotkeyAction>())
            HotkeyActionOptions.Add(new Option<HotkeyAction>(action, Loc.T($"Action{action}")));

        UpdateSunTimes();
    }

    private void UpdateSunTimes()
    {
        var s = _app.Settings.Current;
        var (rise, set) = SunCalculator.Calculate(DateOnly.FromDateTime(DateTime.Now), s.Latitude, s.Longitude);
        SunTimesText = rise is { } r && set is { } t
            ? Loc.F("SunTimes", r.ToString("HH:mm"), t.ToString("HH:mm"))
            : Loc.T("SunTimesNone");
    }

    private async Task RunScheduleRuleAsync(ScheduleRule rule)
    {
        if (!string.IsNullOrWhiteSpace(rule.Profile))
            await ApplyProfileByNameAsync(rule.Profile);

        if (rule.Brightness is { } brightness)
        {
            foreach (var monitor in Monitors)
                monitor.SetBrightnessPercent(brightness);
            SyncGlobalBrightness();
        }
    }

    [RelayCommand]
    private void AddScheduleRule()
    {
        var rule = new ScheduleRule { Time = DateTime.Now.AddMinutes(5).ToString("HH:mm", CultureInfo.InvariantCulture), Brightness = 50 };
        _app.Settings.Current.Schedule.Add(rule);
        ScheduleRules.Add(new ScheduleRuleViewModel(rule, _app.Settings.SaveSoon));
        _app.Settings.SaveSoon();
    }

    [RelayCommand]
    private void RemoveScheduleRule(ScheduleRuleViewModel? item)
    {
        if (item is null)
            return;
        _app.Settings.Current.Schedule.Remove(item.Model);
        ScheduleRules.Remove(item);
        _app.Settings.SaveSoon();
    }

    [RelayCommand]
    private void AddAppRule()
    {
        var rule = new AppRule { Profile = ProfileNames.FirstOrDefault() ?? string.Empty };
        _app.Settings.Current.AppRules.Add(rule);
        AppRules.Add(new AppRuleViewModel(rule, _app.Settings.SaveSoon));
        _app.Settings.SaveSoon();
    }

    [RelayCommand]
    private void RemoveAppRule(AppRuleViewModel? item)
    {
        if (item is null)
            return;
        _app.Settings.Current.AppRules.Remove(item.Model);
        AppRules.Remove(item);
        _app.Settings.SaveSoon();
    }

    [RelayCommand]
    private void AddHotkey()
    {
        var binding = new HotkeyBinding { Action = HotkeyAction.ApplyProfile, Argument = ProfileNames.FirstOrDefault(), Key = Key.None };
        _app.Settings.Current.Hotkeys.Add(binding);
        Hotkeys.Add(new HotkeyViewModel(binding, OnHotkeyChanged));
        _app.Settings.SaveSoon();
    }

    [RelayCommand]
    private void RemoveHotkey(HotkeyViewModel? item)
    {
        if (item is null)
            return;
        _app.Settings.Current.Hotkeys.Remove(item.Model);
        Hotkeys.Remove(item);
        OnHotkeyChanged();
    }

    [RelayCommand]
    private void ResetHotkeys()
    {
        _app.Settings.Current.Hotkeys = HotkeyBinding.Defaults();
        ReloadAutomationLists();
        OnHotkeyChanged();
    }

    private void OnHotkeyChanged()
    {
        _app.Settings.SaveSoon();
        HotkeysChanged?.Invoke();
    }

    /// <summary>App, kayıt sonucunu bildirir: çakışan kısayollar işaretlenir.</summary>
    public void SetHotkeyConflicts(IReadOnlyList<HotkeyBinding> failed)
    {
        foreach (var hotkey in Hotkeys)
            hotkey.IsConflicting = failed.Contains(hotkey.Model);
    }
}
