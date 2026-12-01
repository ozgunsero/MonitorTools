using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MonitorTools.Localization;
using MonitorTools.Models;

namespace MonitorTools.ViewModels;

/// <summary>Profiller sayfasındaki bir profil kartı.</summary>
public partial class ProfileItemViewModel(Profile profile, Action changed) : ObservableObject
{
    public Profile Model { get; } = profile;

    public string Name => Model.Name;

    /// <summary>"VG248: parlaklık 40 · kontrast 70 · HDMI 1" satırları.</summary>
    public IReadOnlyList<string> Lines => Model.Monitors.Select(Describe).ToArray();

    public bool IncludeDisplayMode
    {
        get => Model.IncludeDisplayMode;
        set
        {
            if (Model.IncludeDisplayMode == value)
                return;
            Model.IncludeDisplayMode = value;
            OnPropertyChanged();
            changed();
        }
    }

    public void Refresh()
    {
        OnPropertyChanged(nameof(Name));
        OnPropertyChanged(nameof(Lines));
    }

    private static string Describe(MonitorState s)
    {
        var parts = new List<string>();
        if (s.Brightness is { } b) parts.Add($"{Loc.T("Brightness")} {b}");
        if (s.Contrast is { } c) parts.Add($"{Loc.T("Contrast")} {c}");
        if (s.Volume is { } v) parts.Add($"{Loc.T("Volume")} {v}");
        if (s.ColorPreset is { } p) parts.Add(VcpCodes.GetColorPresetName(p));
        if (s.Input is { } i) parts.Add(VcpCodes.GetInputName(i));
        if (s is { Width: { } w, Height: { } h, Frequency: { } f }) parts.Add($"{w}×{h} {f} Hz");
        if (s.Hdr is { } hdr) parts.Add(hdr ? "HDR" : "SDR");
        return $"{s.Name}:  {string.Join(" · ", parts)}";
    }
}

public partial class MainViewModel
{
    public ObservableCollection<ProfileItemViewModel> Profiles { get; } = [];

    /// <summary>Profil seçim listeleri (zamanlama, uygulama kuralı, kısayol) için adlar.</summary>
    public ObservableCollection<string> ProfileNames { get; } = [];

    [ObservableProperty] private bool _hasNoProfiles;

    private void InitializeProfiles()
    {
        foreach (var profile in _app.Settings.Current.Profiles)
            Profiles.Add(new ProfileItemViewModel(profile, _app.Settings.SaveSoon));
        RefreshProfileNames();
    }

    private void RefreshProfileNames()
    {
        ProfileNames.Clear();
        foreach (var profile in Profiles)
            ProfileNames.Add(profile.Name);
        HasNoProfiles = Profiles.Count == 0;

        // Otomasyon satırlarındaki profil listeleri yeni adlarla yeniden kurulur.
        if (_scheduler is not null)
            ReloadAutomationLists();
    }

    private List<MonitorState> CaptureAll(bool includeInput, bool includeDisplay) =>
        Monitors.Select(m => m.CaptureState(includeInput, includeDisplay)).ToList();

    /// <summary>Tüm monitörlerin şu anki ayarlarını yeni bir profil olarak kaydeder.</summary>
    [RelayCommand]
    private void SaveProfile()
    {
        if (Monitors.Count == 0)
            return;

        var name = _app.Dialogs.Prompt(Loc.T("NewProfile"), Loc.T("ProfileNamePrompt"), Loc.F("ProfileDefaultName", Profiles.Count + 1));
        if (string.IsNullOrWhiteSpace(name))
            return;

        name = name.Trim();
        var existing = Profiles.FirstOrDefault(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase));
        if (existing is not null && !_app.Dialogs.Confirm(Loc.T("NewProfile"), Loc.F("ProfileOverwrite", name), Loc.T("Overwrite")))
            return;

        var profile = existing?.Model ?? new Profile { Name = name };
        profile.Monitors = CaptureAll(includeInput: true, includeDisplay: true);

        if (existing is null)
        {
            _app.Settings.Current.Profiles.Add(profile);
            Profiles.Add(new ProfileItemViewModel(profile, _app.Settings.SaveSoon));
        }
        else
        {
            existing.Refresh();
        }

        _app.Settings.SaveSoon();
        RefreshProfileNames();
        StatusText = Loc.F("ProfileSaved", name);
    }

    [RelayCommand]
    private async Task ApplyProfileAsync(ProfileItemViewModel? item)
    {
        if (item is not null)
            await ApplyProfileAsync(item.Model);
    }

    [RelayCommand]
    private void UpdateProfile(ProfileItemViewModel? item)
    {
        if (item is null || Monitors.Count == 0)
            return;

        item.Model.Monitors = CaptureAll(includeInput: true, includeDisplay: true);
        item.Refresh();
        _app.Settings.SaveSoon();
        StatusText = Loc.F("ProfileSaved", item.Name);
    }

    [RelayCommand]
    private void RenameProfile(ProfileItemViewModel? item)
    {
        if (item is null)
            return;

        var name = _app.Dialogs.Prompt(Loc.T("RenameProfile"), Loc.T("ProfileNamePrompt"), item.Name);
        if (string.IsNullOrWhiteSpace(name) || name.Trim() == item.Name)
            return;

        var old = item.Name;
        item.Model.Name = name.Trim();
        // Profile bağlı kuralları ve kısayolları da yeni ada taşı.
        foreach (var rule in _app.Settings.Current.Schedule.Where(r => r.Profile == old))
            rule.Profile = item.Model.Name;
        foreach (var rule in _app.Settings.Current.AppRules.Where(r => r.Profile == old))
            rule.Profile = item.Model.Name;
        foreach (var key in _app.Settings.Current.Hotkeys.Where(h => h.Action == HotkeyAction.ApplyProfile && h.Argument == old))
            key.Argument = item.Model.Name;

        item.Refresh();
        _app.Settings.SaveSoon();
        RefreshProfileNames();
        ReloadAutomationLists();
    }

    [RelayCommand]
    private void DeleteProfile(ProfileItemViewModel? item)
    {
        if (item is null || !_app.Dialogs.Confirm(Loc.T("DeleteProfile"), Loc.F("ProfileDeleteConfirm", item.Name), Loc.T("Delete"), danger: true))
            return;

        _app.Settings.Current.Profiles.Remove(item.Model);
        Profiles.Remove(item);
        _app.Settings.SaveSoon();
        RefreshProfileNames();
    }

    public Task ApplyProfileByNameAsync(string name)
    {
        var profile = _app.Settings.Current.Profiles.FirstOrDefault(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase));
        return profile is null ? Task.CompletedTask : ApplyProfileAsync(profile);
    }

    private async Task ApplyProfileAsync(Profile profile)
    {
        StatusText = Loc.F("ProfileApplying", profile.Name);
        foreach (var state in profile.Monitors)
        {
            var monitor = Monitors.FirstOrDefault(m => m.Key == state.Key)
                          ?? Monitors.FirstOrDefault(m => m.Title == state.Name);
            if (monitor is not null)
                await monitor.ApplyStateAsync(state, profile.IncludeDisplayMode);
        }

        SyncGlobalBrightness();
        StatusText = Loc.F("ProfileApplied", profile.Name);
    }

    /// <summary>Uygulama kuralı bittiğinde önceki duruma dönmek için.</summary>
    private async Task RestoreStatesAsync(IReadOnlyList<MonitorState> states)
    {
        foreach (var state in states)
        {
            if (Monitors.FirstOrDefault(m => m.Key == state.Key) is { } monitor)
                await monitor.ApplyStateAsync(state, includeDisplay: true);
        }

        SyncGlobalBrightness();
    }
}
