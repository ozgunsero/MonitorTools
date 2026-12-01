using System.Collections.ObjectModel;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MonitorTools.Localization;
using MonitorTools.Models;
using MonitorTools.Services;

namespace MonitorTools.ViewModels;

/// <summary>Uygulama kabuğu: kenar çubuğu sayfaları, monitör listesi ve arka plan otomasyonu.</summary>
public partial class MainViewModel : ObservableObject
{
    private readonly AppServices _app;
    private readonly DispatcherTimer _rescanTimer = new() { Interval = TimeSpan.FromSeconds(1.5) };
    private string _topologySignature = string.Empty;
    private bool _applyingGlobal;
    private bool _firstLoadDone;

    public MainViewModel(AppServices app)
    {
        _app = app;
        _rescanTimer.Tick += async (_, _) => await CheckTopologyAsync();
        UpdateService = new UpdateService(app.Settings);
        InitializeSettings();
        InitializeProfiles();
        InitializeAutomation();
        Loc.Instance.LanguageChanged += OnLanguageChanged;
    }

    public AppServices App => _app;

    public ObservableCollection<MonitorViewModel> Monitors { get; } = [];

    /// <summary>Etkin sayfa: Monitors · Profiles · Automation · Settings.</summary>
    [ObservableProperty] private string _page = "Monitors";

    [ObservableProperty] private bool _isBusy;
    [ObservableProperty] private bool _hasNoMonitors;
    [ObservableProperty] private string _statusText = string.Empty;

    /// <summary>Tüm monitörlerin parlaklığını birlikte ayarlayan kaydırıcı (%).</summary>
    [ObservableProperty] private int _globalBrightness = 50;
    [ObservableProperty] private bool _hasMultipleMonitors;

    [RelayCommand]
    private void SelectPage(string? page)
    {
        if (!string.IsNullOrEmpty(page))
            Page = page;
    }

    /// <summary>Kısayolla pencereyi göster/gizle, tepsi menüsünü aç.</summary>
    public event Action? ToggleWindowRequested;
    public event Action? FlyoutRequested;

    /// <summary>Monitörleri yeniden tarar ve her birinin değerlerini okur.</summary>
    [RelayCommand]
    public async Task RefreshAsync()
    {
        if (IsBusy)
            return;

        IsBusy = true;
        StatusText = Loc.T("Scanning");

        try
        {
            // Eski kartların bekleyen yazmaları, handle'lar yok edilmeden önce iptal edilir.
            foreach (var old in Monitors)
            {
                old.StateChanged -= OnMonitorStateChanged;
                old.Detach();
            }

            Monitors.Clear();
            _topologySignature = MonitorService.GetTopologySignature();
            var monitors = await _app.Monitors.RefreshAsync();

            var index = 1;
            foreach (var monitor in monitors)
            {
                var vm = new MonitorViewModel(_app, monitor, index++);
                vm.StateChanged += OnMonitorStateChanged;
                Monitors.Add(vm);
            }

            HasNoMonitors = Monitors.Count == 0;
            HasMultipleMonitors = Monitors.Count > 1;
            StatusText = HasNoMonitors ? Loc.T("NoMonitorsFound") : Loc.F("MonitorsFound", Monitors.Count);

            // Her monitör kendi handle'ı ve kendi kilidiyle, birbirinden bağımsız okunur.
            await Task.WhenAll(Monitors.Select(m => m.LoadAsync()));
            SyncGlobalBrightness();

            if (!_firstLoadDone)
            {
                _firstLoadDone = true;
                await OnFirstLoadAsync();
            }
        }
        catch (Exception ex)
        {
            StatusText = Loc.F("ScanError", ex.Message);
        }
        finally
        {
            IsBusy = false;
        }
    }

    /// <summary>İlk taramadan sonra: son durumları geri yükle, zamanlamanın şimdiki dönemini uygula.</summary>
    private async Task OnFirstLoadAsync()
    {
        var s = _app.Settings.Current;
        if (s.RestoreOnStartup)
        {
            foreach (var monitor in Monitors)
            {
                if (s.LastStates.TryGetValue(monitor.Key, out var state))
                    await monitor.ApplyStateAsync(state, includeDisplay: false);
            }
        }

        if (_scheduler is not null)
            await _scheduler.ApplyCurrentAsync();
    }

    private void OnMonitorStateChanged(MonitorViewModel monitor)
    {
        _app.Settings.Current.LastStates[monitor.Key] = monitor.CaptureState(includeInput: false, includeDisplay: false);
        _app.Settings.SaveSoon();
        SyncGlobalBrightness();
    }

    private void SyncGlobalBrightness()
    {
        var supported = Monitors.Where(m => m.SupportsBrightness).ToArray();
        if (supported.Length == 0)
            return;

        _applyingGlobal = true;
        GlobalBrightness = (int)Math.Round(supported.Average(m => m.BrightnessPercent));
        _applyingGlobal = false;
    }

    partial void OnGlobalBrightnessChanged(int value)
    {
        if (_applyingGlobal)
            return;

        foreach (var monitor in Monitors)
            monitor.SetBrightnessPercent(value);
    }

    // ───────────────────────────── Topoloji (Win+P) ─────────────────────────────

    [RelayCommand]
    private Task SetTopologyAsync(string? value)
    {
        if (!Enum.TryParse<DisplayTopology>(value, out var topology))
            return Task.CompletedTask;

        using (DisplayGuard.Enter())
        {
            if (!DisplaySettingsService.SetTopology(topology))
                StatusText = Loc.T("TopologyFailed");
        }

        // Ekranlar yeniden düzenlenince kartları yenile.
        _rescanTimer.Stop();
        _rescanTimer.Interval = TimeSpan.FromSeconds(3.5);
        _rescanTimer.Start();
        return Task.CompletedTask;
    }

    // ───────────────────────────── Otomatik yeniden tarama ─────────────────────────────

    /// <summary>WM_DISPLAYCHANGE / WM_DEVICECHANGE geldiğinde çağrılır; kısa bir gecikmeyle kontrol eder.</summary>
    public void OnDisplayEnvironmentChanged()
    {
        if (!_app.Settings.Current.AutoRescan)
            return;

        _rescanTimer.Stop();
        _rescanTimer.Interval = TimeSpan.FromSeconds(1.5);
        _rescanTimer.Start();
    }

    private async Task CheckTopologyAsync()
    {
        _rescanTimer.Stop();
        if (IsBusy || DisplayGuard.IsBusy)
        {
            // Kendi yaptığımız değişiklik ya da süren tarama: biraz sonra tekrar bak.
            _rescanTimer.Interval = TimeSpan.FromSeconds(2);
            _rescanTimer.Start();
            return;
        }

        var signature = MonitorService.GetTopologySignature();
        if (signature != _topologySignature)
        {
            await RefreshAsync();
        }
        else
        {
            // Yalnızca çözünürlük/yön değişti: kartları yeniden kurmadan Windows ayarlarını tazele.
            foreach (var monitor in Monitors)
                monitor.LoadDisplaySettings();
        }
    }

    // ───────────────────────────── Kısayollar ─────────────────────────────

    public async Task ExecuteHotkeyAsync(HotkeyBinding binding)
    {
        switch (binding.Action)
        {
            case HotkeyAction.BrightnessUp:
                foreach (var m in Monitors) m.AdjustBrightness(10);
                break;
            case HotkeyAction.BrightnessDown:
                foreach (var m in Monitors) m.AdjustBrightness(-10);
                break;
            case HotkeyAction.ContrastUp:
                foreach (var m in Monitors) m.AdjustContrast(10);
                break;
            case HotkeyAction.ContrastDown:
                foreach (var m in Monitors) m.AdjustContrast(-10);
                break;
            case HotkeyAction.ApplyProfile when !string.IsNullOrWhiteSpace(binding.Argument):
                await ApplyProfileByNameAsync(binding.Argument);
                break;
            case HotkeyAction.NextInput:
                var index = int.TryParse(binding.Argument, out var n) ? n : 1;
                if (index >= 1 && index <= Monitors.Count)
                    await Monitors[index - 1].NextInputAsync();
                break;
            case HotkeyAction.ToggleWindow:
                ToggleWindowRequested?.Invoke();
                break;
            case HotkeyAction.ShowFlyout:
                FlyoutRequested?.Invoke();
                break;
            case HotkeyAction.MonitorsOff:
                // Tüm ekranları Windows güç yönetimiyle kapatır (fare/klavye ile açılır).
                Native.NativeMethods.PostMessage((IntPtr)Native.NativeMethods.HWND_BROADCAST,
                    Native.NativeMethods.WM_SYSCOMMAND, Native.NativeMethods.SC_MONITORPOWER, 2);
                break;
        }

        SyncGlobalBrightness();
    }

    private void OnLanguageChanged()
    {
        RefreshAutomationTexts();
        RefreshSettingsTexts();
        _ = RefreshAsync(); // kart metinleri (durum, seçenek adları) yeni dilde yeniden oluşsun
    }

    public void Shutdown()
    {
        _scheduler?.Dispose();
        _appRules?.Dispose();
        _rescanTimer.Stop();
        foreach (var monitor in Monitors)
            monitor.Detach();
    }
}
