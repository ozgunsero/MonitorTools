using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MonitorTools.Localization;
using MonitorTools.Models;
using MonitorTools.Services;

namespace MonitorTools.ViewModels;

/// <summary>Çözünürlük seçeneği.</summary>
public sealed record ResolutionOption(int Width, int Height)
{
    public override string ToString() => $"{Width} × {Height}";
}

/// <summary>Yenileme hızı seçeneği.</summary>
public sealed record RefreshRateOption(int Frequency)
{
    public override string ToString() => $"{Frequency} Hz";
}

/// <summary>Ölçek seçeneği (%); önerilen değer işaretlenir.</summary>
public sealed record ScaleOption(int Percent, bool IsRecommended)
{
    public override string ToString() => IsRecommended ? $"%{Percent} ({Loc.T("Recommended")})" : $"%{Percent}";
}

/// <summary>
/// Kartın Windows ekran ayarları bölümü: çözünürlük, yenileme hızı, yön, ölçek, HDR,
/// SDR parlaklığı, birincil ekran ve ekranı ayırma. Bunlar DDC/CI ile değil işletim sistemi üzerinden değişir.
/// </summary>
public partial class MonitorViewModel
{
    /// <summary>Okunan değerler UI'a basılırken mod değişikliğini tetiklememek için.</summary>
    private bool _applyingDisplay;
    private IReadOnlyList<DisplayMode> _modes = [];
    private DisplayMode? _currentMode;
    private CancellationTokenSource? _sdrCts;

    public ObservableCollection<ResolutionOption> Resolutions { get; } = [];

    public ObservableCollection<RefreshRateOption> RefreshRates { get; } = [];

    public ObservableCollection<ScaleOption> Scales { get; } = [];

    [ObservableProperty] private bool _supportsDisplayModes;
    [ObservableProperty] private ResolutionOption? _selectedResolution;
    [ObservableProperty] private RefreshRateOption? _selectedRefreshRate;
    [ObservableProperty] private bool _supportsHdr;
    [ObservableProperty] private bool _isHdrEnabled;
    [ObservableProperty] private bool _supportsSdrLevel;
    [ObservableProperty] private int _sdrNits = 240;
    [ObservableProperty] private bool _isDisplayIdle = true;
    [ObservableProperty] private int _orientation;
    [ObservableProperty] private bool _supportsScale;
    [ObservableProperty] private ScaleOption? _selectedScale;
    [ObservableProperty] private bool _isDisplayOpen;

    /// <summary>Windows'tan mod listesini, geçerli modu, yönü, ölçeği ve HDR durumunu okur.</summary>
    public void LoadDisplaySettings()
    {
        var device = _monitor.DeviceName;
        if (string.IsNullOrWhiteSpace(device))
            return;

        _applyingDisplay = true;
        try
        {
            _modes = DisplaySettingsService.GetModes(device);
            _currentMode = DisplaySettingsService.GetCurrentMode(device);

            Resolutions.Clear();
            foreach (var resolution in _modes.Select(m => new ResolutionOption(m.Width, m.Height)).Distinct())
                Resolutions.Add(resolution);

            SelectedResolution = _currentMode is { } current
                ? Resolutions.FirstOrDefault(r => r.Width == current.Width && r.Height == current.Height)
                : null;

            FillRefreshRates();
            SelectedRefreshRate = RefreshRates.FirstOrDefault(r => r.Frequency == _currentMode?.Frequency);
            SupportsDisplayModes = SelectedResolution is not null && Resolutions.Count > 0;

            Orientation = DisplaySettingsService.GetOrientation(device) ?? 0;
            OnPropertyChanged(nameof(Orientation)); // geri alınan seçimde radyo düğmelerini eşitle

            Scales.Clear();
            if (DisplaySettingsService.GetDpiScale(device) is { } dpi)
            {
                foreach (var percent in dpi.Available)
                    Scales.Add(new ScaleOption(percent, percent == dpi.Recommended));
                SelectedScale = Scales.FirstOrDefault(s => s.Percent == dpi.Current);
            }

            SupportsScale = Scales.Count > 1 && SelectedScale is not null;

            var hdr = DisplaySettingsService.GetHdrState(device);
            SupportsHdr = hdr?.Supported == true;
            IsHdrEnabled = hdr?.Enabled == true;

            var sdr = IsHdrEnabled ? DisplaySettingsService.GetSdrWhiteNits(device) : null;
            SupportsSdrLevel = sdr is not null;
            if (sdr is { } nits)
                SdrNits = Math.Clamp(nits, 80, 480);
        }
        finally
        {
            _applyingDisplay = false;
        }

        Subtitle = BuildSubtitle();
    }

    /// <summary>Seçili çözünürlükte kullanılabilen yenileme hızları.</summary>
    private void FillRefreshRates()
    {
        RefreshRates.Clear();
        if (SelectedResolution is not { } resolution)
            return;

        foreach (var mode in _modes.Where(m => m.Width == resolution.Width && m.Height == resolution.Height))
            RefreshRates.Add(new RefreshRateOption(mode.Frequency));
    }

    partial void OnSelectedResolutionChanged(ResolutionOption? value)
    {
        if (_applyingDisplay || value is null)
            return;

        // Yeni çözünürlükte mevcut Hz varsa onu koru, yoksa en yükseğini seç.
        var rates = _modes.Where(m => m.Width == value.Width && m.Height == value.Height).Select(m => m.Frequency).ToArray();
        if (rates.Length == 0)
            return;

        var frequency = _currentMode is { } current && rates.Contains(current.Frequency) ? current.Frequency : rates.Max();
        _ = ApplyModeAsync(new DisplayMode(value.Width, value.Height, frequency), confirm: true);
    }

    partial void OnSelectedRefreshRateChanged(RefreshRateOption? value)
    {
        if (_applyingDisplay || value is null || SelectedResolution is not { } resolution)
            return;

        _ = ApplyModeAsync(new DisplayMode(resolution.Width, resolution.Height, value.Frequency), confirm: true);
    }

    /// <summary>
    /// Bir Windows ekran değişikliğini uygular, ardından (istenirse) kullanıcıdan onay ister;
    /// onay gelmezse (ör. ekran karardıysa süre dolunca) geri alır.
    /// </summary>
    private async Task RunDisplayChangeAsync(Func<int> apply, Func<int>? revert, string confirmMessage, string doneStatus, string revertedStatus)
    {
        if (!IsDisplayIdle || _detached)
            return;

        IsDisplayIdle = false;
        using var guard = DisplayGuard.Enter();
        try
        {
            var result = await Task.Run(apply);
            if (result != 0)
            {
                HasError = true;
                Status = Loc.F("DisplayChangeFailed", DisplaySettingsService.DescribeResult(result));
            }
            else if (revert is null || _app.Dialogs.KeepDisplayChange(confirmMessage))
            {
                HasError = false;
                Status = doneStatus;
            }
            else
            {
                await Task.Run(revert);
                HasError = false;
                Status = revertedStatus;
            }
        }
        catch (Exception ex)
        {
            HasError = true;
            Status = Loc.F("DisplayError", ex.Message);
        }
        finally
        {
            IsDisplayIdle = true;
            LoadDisplaySettings();
        }
    }

    private Task ApplyModeAsync(DisplayMode target, bool confirm)
    {
        if (_currentMode is not { } previous || target == previous)
            return Task.CompletedTask;

        var device = _monitor.DeviceName;
        return RunDisplayChangeAsync(
            () => DisplaySettingsService.SetMode(device, target),
            confirm ? () => DisplaySettingsService.SetMode(device, previous) : null,
            Loc.F("KeepModeMessage", Title, target),
            Loc.F("ModeStatus", target),
            Loc.F("ModeReverted", previous));
    }

    /// <summary>0 yatay · 1 dikey · 2 ters yatay · 3 ters dikey.</summary>
    [RelayCommand]
    private Task SetOrientationAsync(string? value)
    {
        if (!int.TryParse(value, out var target) || target == Orientation)
            return Task.CompletedTask;

        var device = _monitor.DeviceName;
        var previous = Orientation;
        var name = Loc.T($"Orientation{target}");
        return RunDisplayChangeAsync(
            () => DisplaySettingsService.SetOrientation(device, target),
            () => DisplaySettingsService.SetOrientation(device, previous),
            Loc.F("KeepOrientationMessage", Title, name),
            Loc.F("OrientationStatus", name),
            Loc.T("OrientationReverted"));
    }

    partial void OnSelectedScaleChanged(ScaleOption? value)
    {
        if (_applyingDisplay || value is null)
            return;

        var device = _monitor.DeviceName;
        _ = RunDisplayChangeAsync(
            () => DisplaySettingsService.SetDpiScale(device, value.Percent) ? 0 : -1,
            null,
            string.Empty,
            Loc.F("ScaleStatus", value.Percent),
            string.Empty);
    }

    [RelayCommand]
    private Task MakePrimaryAsync()
    {
        if (_monitor.IsPrimary)
            return Task.CompletedTask;

        var device = _monitor.DeviceName;
        return RunDisplayChangeAsync(
            () => DisplaySettingsService.SetPrimary(device),
            null,
            string.Empty,
            Loc.T("PrimaryStatus"),
            string.Empty);
    }

    /// <summary>Ekranı masaüstünden ayırır; onaylanmazsa "Genişlet" topolojisiyle geri getirir.</summary>
    [RelayCommand]
    private Task DetachDisplayAsync()
    {
        if (!_app.Dialogs.Confirm($"{Title} — {Loc.T("DetachDisplay")}", Loc.T("DetachWarning"), Loc.T("DetachDisplay"), danger: true))
            return Task.CompletedTask;

        var device = _monitor.DeviceName;
        return RunDisplayChangeAsync(
            () => DisplaySettingsService.Detach(device),
            () => DisplaySettingsService.SetTopology(DisplayTopology.Extend) ? 0 : -1,
            Loc.F("KeepDetachMessage", Title),
            Loc.T("DetachStatus"),
            Loc.T("DetachReverted"));
    }

    partial void OnIsHdrEnabledChanged(bool value)
    {
        if (!_applyingDisplay)
            _ = SetHdrAsync(value);
    }

    private async Task SetHdrAsync(bool enable)
    {
        if (!IsDisplayIdle || _detached)
            return;

        var device = _monitor.DeviceName;
        IsDisplayIdle = false;
        using var guard = DisplayGuard.Enter();
        try
        {
            var ok = await Task.Run(() => DisplaySettingsService.SetHdr(device, enable));
            await Task.Delay(600); // Windows'un durumu güncellemesi için
            HasError = !ok;
            Status = ok ? Loc.T(enable ? "HdrOn" : "HdrOff") : Loc.T("HdrFailed");
        }
        catch (Exception ex)
        {
            HasError = true;
            Status = Loc.F("HdrError", ex.Message);
        }
        finally
        {
            IsDisplayIdle = true;
            LoadDisplaySettings();
        }
    }

    /// <summary>SDR içerik parlaklığı: sürüklerken değil, durduğunda yazılır.</summary>
    async partial void OnSdrNitsChanged(int value)
    {
        if (_applyingDisplay || _detached)
            return;

        _sdrCts?.Cancel();
        var cts = _sdrCts = new CancellationTokenSource();
        try
        {
            await Task.Delay(250, cts.Token);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        var device = _monitor.DeviceName;
        var ok = await Task.Run(() => DisplaySettingsService.SetSdrWhiteNits(device, value));
        HasError = !ok;
        Status = ok ? Loc.F("SdrStatus", value) : Loc.T("SdrFailed");
    }

    /// <summary>Profildeki ekran modunu ve HDR durumunu onay sormadan uygular.</summary>
    private async Task ApplyDisplayStateAsync(MonitorState state)
    {
        if (state is { Width: { } w, Height: { } h, Frequency: { } f }
            && _modes.Any(m => m.Width == w && m.Height == h && m.Frequency == f))
        {
            await ApplyModeAsync(new DisplayMode(w, h, f), confirm: false);
        }

        if (state.Hdr is { } hdr && SupportsHdr && hdr != IsHdrEnabled)
        {
            _applyingDisplay = true;
            IsHdrEnabled = hdr;
            _applyingDisplay = false;
            await SetHdrAsync(hdr);
        }
    }
}
