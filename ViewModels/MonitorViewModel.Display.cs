using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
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

/// <summary>
/// Kartın Windows ekran ayarları bölümü: çözünürlük, yenileme hızı ve HDR.
/// Bu ayarlar DDC/CI ile değil işletim sistemi üzerinden değişir.
/// </summary>
public partial class MonitorViewModel
{
    /// <summary>Okunan değerler UI'a basılırken mod değişikliğini tetiklememek için.</summary>
    private bool _applyingDisplay;
    private IReadOnlyList<DisplayMode> _modes = [];
    private DisplayMode? _currentMode;

    public ObservableCollection<ResolutionOption> Resolutions { get; } = [];

    public ObservableCollection<RefreshRateOption> RefreshRates { get; } = [];

    [ObservableProperty] private bool _supportsDisplayModes;
    [ObservableProperty] private ResolutionOption? _selectedResolution;
    [ObservableProperty] private RefreshRateOption? _selectedRefreshRate;
    [ObservableProperty] private bool _supportsHdr;
    [ObservableProperty] private bool _isHdrEnabled;
    [ObservableProperty] private bool _isDisplayIdle = true;

    /// <summary>Windows'tan mod listesini, geçerli modu ve HDR durumunu okur.</summary>
    private void LoadDisplaySettings()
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

            var hdr = DisplaySettingsService.GetHdrState(device);
            SupportsHdr = hdr?.Supported == true;
            IsHdrEnabled = hdr?.Enabled == true;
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
        _ = ApplyModeAsync(new DisplayMode(value.Width, value.Height, frequency));
    }

    partial void OnSelectedRefreshRateChanged(RefreshRateOption? value)
    {
        if (_applyingDisplay || value is null || SelectedResolution is not { } resolution)
            return;

        _ = ApplyModeAsync(new DisplayMode(resolution.Width, resolution.Height, value.Frequency));
    }

    /// <summary>
    /// Modu uygular, ardından kullanıcıdan onay ister; onay gelmezse (ör. ekran karardıysa
    /// süre dolunca) önceki moda döner.
    /// </summary>
    private async Task ApplyModeAsync(DisplayMode target)
    {
        if (!IsDisplayIdle || _detached || _currentMode is not { } previous || target == previous)
            return;

        var device = _monitor.DeviceName;
        IsDisplayIdle = false;
        try
        {
            var result = await Task.Run(() => DisplaySettingsService.SetMode(device, target));
            if (result != 0)
            {
                HasError = true;
                Status = $"Ekran modu uygulanamadı: {DisplaySettingsService.DescribeResult(result)}.";
            }
            else if (_keepDisplayChange($"{Title} artık {target} modunda."))
            {
                HasError = false;
                Status = $"Ekran modu: {target}";
            }
            else
            {
                await Task.Run(() => DisplaySettingsService.SetMode(device, previous));
                HasError = false;
                Status = $"Ekran modu geri alındı: {previous}";
            }
        }
        catch (Exception ex)
        {
            HasError = true;
            Status = $"Ekran modu hatası: {ex.Message}";
        }
        finally
        {
            IsDisplayIdle = true;
            LoadDisplaySettings();
        }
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
        try
        {
            var ok = await Task.Run(() => DisplaySettingsService.SetHdr(device, enable));
            await Task.Delay(600); // Windows'un durumu güncellemesi için
            HasError = !ok;
            Status = ok
                ? (enable ? "HDR açıldı" : "HDR kapatıldı")
                : "HDR durumu değiştirilemedi.";
        }
        catch (Exception ex)
        {
            HasError = true;
            Status = $"HDR hatası: {ex.Message}";
        }
        finally
        {
            IsDisplayIdle = true;
            LoadDisplaySettings();
        }
    }
}
