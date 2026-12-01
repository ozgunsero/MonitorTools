using System.Diagnostics;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MonitorTools.Localization;
using MonitorTools.Models;
using MonitorTools.Services;

namespace MonitorTools.ViewModels;

public partial class MainViewModel
{
    public UpdateService UpdateService { get; }

    public IReadOnlyList<LanguageOption> Languages => Loc.Languages;

    public string VersionText => Loc.F("VersionN", AppInfo.VersionText);

    [ObservableProperty] private bool _isUpdateBusy;
    [ObservableProperty] private string _updateStatus = string.Empty;
    [ObservableProperty] private UpdateInfo? _availableUpdate;
    [ObservableProperty] private double _downloadProgress;
    [ObservableProperty] private bool _hasToken;

    /// <summary>Kurulum sonrası yeniden başlatma: App mutex'i bırakıp kapanır.</summary>
    public event Action? RestartForUpdateRequested;

    private void InitializeSettings()
    {
        HasToken = _app.Settings.GetToken() is not null;
        // Kayıt defteri dışarıdan değişmiş olabilir: gerçek durumu göster.
        _app.Settings.Current.StartWithWindows = StartupService.IsEnabled();
    }

    private void RefreshSettingsTexts()
    {
        OnPropertyChanged(nameof(VersionText));
        if (AvailableUpdate is { } update)
            UpdateStatus = Loc.F("UpdateAvailable", update.Version);
    }

    public AppTheme Theme
    {
        get => _app.Settings.Current.Theme;
        set
        {
            _app.Settings.Current.Theme = value;
            ThemeManager.Apply(value);
            OnPropertyChanged();
            _app.Settings.SaveSoon();
        }
    }

    public LanguageOption Language
    {
        get => Loc.Languages.FirstOrDefault(l => l.Code == _app.Settings.Current.Language) ?? Loc.Languages[0];
        set
        {
            if (value is null || value.Code == _app.Settings.Current.Language)
                return;
            _app.Settings.Current.Language = value.Code;
            _app.Settings.SaveSoon();
            Loc.Instance.SetLanguage(value.Code);
            OnPropertyChanged();
        }
    }

    public bool StartWithWindows
    {
        get => _app.Settings.Current.StartWithWindows;
        set
        {
            try
            {
                StartupService.SetEnabled(value);
                _app.Settings.Current.StartWithWindows = value;
                _app.Settings.SaveSoon();
            }
            catch (Exception ex)
            {
                StatusText = Loc.F("StartupFailed", ex.Message);
            }

            OnPropertyChanged();
        }
    }

    public bool CloseToTray
    {
        get => _app.Settings.Current.CloseToTray;
        set { _app.Settings.Current.CloseToTray = value; OnPropertyChanged(); _app.Settings.SaveSoon(); }
    }

    public bool RestoreOnStartup
    {
        get => _app.Settings.Current.RestoreOnStartup;
        set { _app.Settings.Current.RestoreOnStartup = value; OnPropertyChanged(); _app.Settings.SaveSoon(); }
    }

    public bool AutoRescan
    {
        get => _app.Settings.Current.AutoRescan;
        set { _app.Settings.Current.AutoRescan = value; OnPropertyChanged(); _app.Settings.SaveSoon(); }
    }

    public bool ConfirmDangerousCodes
    {
        get => _app.Settings.Current.ConfirmDangerousCodes;
        set { _app.Settings.Current.ConfirmDangerousCodes = value; OnPropertyChanged(); _app.Settings.SaveSoon(); }
    }

    public bool CheckUpdatesOnStartup
    {
        get => _app.Settings.Current.Update.CheckOnStartup;
        set { _app.Settings.Current.Update.CheckOnStartup = value; OnPropertyChanged(); _app.Settings.SaveSoon(); }
    }

    public string UpdateRepository
    {
        get => $"{_app.Settings.Current.Update.Owner}/{_app.Settings.Current.Update.Repository}";
        set
        {
            var parts = (value ?? string.Empty).Trim().Split('/', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            if (parts.Length == 2)
            {
                _app.Settings.Current.Update.Owner = parts[0];
                _app.Settings.Current.Update.Repository = parts[1];
                _app.Settings.SaveSoon();
            }

            OnPropertyChanged();
        }
    }

    /// <summary>PasswordBox'tan gelir; metin olarak saklanmaz, DPAPI ile şifrelenir.</summary>
    public void SetToken(string? token)
    {
        _app.Settings.SetToken(token);
        HasToken = !string.IsNullOrWhiteSpace(token);
        UpdateStatus = HasToken ? Loc.T("TokenSaved") : Loc.T("TokenCleared");
    }

    [RelayCommand]
    private void ClearToken() => SetToken(null);

    /// <summary>GitHub'daki son sürümü sorgular. <paramref name="silent"/>: açılıştaki kontrol (hata göstermez).</summary>
    public async Task CheckForUpdatesAsync(bool silent)
    {
        if (IsUpdateBusy)
            return;

        IsUpdateBusy = true;
        if (!silent)
            UpdateStatus = Loc.T("UpdateChecking");

        try
        {
            var latest = await UpdateService.GetLatestAsync();
            _app.Settings.Current.Update.LastCheck = DateTimeOffset.Now;
            _app.Settings.SaveSoon();

            if (latest.IsNewerThan(AppInfo.Version))
            {
                AvailableUpdate = latest;
                UpdateStatus = Loc.F("UpdateAvailable", latest.Version);
            }
            else
            {
                AvailableUpdate = null;
                UpdateStatus = Loc.F("UpdateUpToDate", AppInfo.VersionText);
            }
        }
        catch (Exception ex) when (ex is UpdateException or System.Net.Http.HttpRequestException or TaskCanceledException or System.Text.Json.JsonException)
        {
            if (!silent)
                UpdateStatus = ex is UpdateException ? ex.Message : Loc.F("UpdateNetworkError", ex.Message);
        }
        finally
        {
            IsUpdateBusy = false;
        }
    }

    [RelayCommand]
    private Task CheckUpdates() => CheckForUpdatesAsync(silent: false);

    [RelayCommand]
    private async Task InstallUpdateAsync()
    {
        if (AvailableUpdate is not { } update || IsUpdateBusy)
            return;

        if (!_app.Dialogs.Confirm(Loc.T("UpdateTitle"), Loc.F("UpdateConfirm", update.Version, AppInfo.VersionText), Loc.T("UpdateInstall")))
            return;

        IsUpdateBusy = true;
        try
        {
            UpdateStatus = Loc.T("UpdateDownloading");
            var progress = new Progress<double>(p =>
            {
                DownloadProgress = p * 100;
                UpdateStatus = Loc.F("UpdateDownloadingPercent", (int)(p * 100));
            });
            var file = await UpdateService.DownloadAsync(update, progress);

            UpdateStatus = Loc.T("UpdateInstalling");
            _app.Settings.Save();
            UpdateService.InstallAndRestart(file);
            RestartForUpdateRequested?.Invoke();
        }
        catch (Exception ex) when (ex is UpdateException or System.Net.Http.HttpRequestException or IOException or UnauthorizedAccessException or TaskCanceledException)
        {
            UpdateStatus = ex is UpdateException ? ex.Message : Loc.F("UpdateNetworkError", ex.Message);
        }
        finally
        {
            IsUpdateBusy = false;
            DownloadProgress = 0;
        }
    }

    [RelayCommand]
    private void OpenReleasePage()
    {
        var url = AvailableUpdate?.HtmlUrl is { Length: > 0 } html
            ? html
            : $"https://github.com/{_app.Settings.Current.Update.Owner}/{_app.Settings.Current.Update.Repository}/releases";
        Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
    }

    [RelayCommand]
    private void OpenSettingsFolder()
    {
        Directory.CreateDirectory(_app.Settings.Directory);
        Process.Start(new ProcessStartInfo(_app.Settings.Directory) { UseShellExecute = true });
    }
}
