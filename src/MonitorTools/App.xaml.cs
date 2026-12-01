using System.IO;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using MonitorTools.Localization;
using MonitorTools.Services;
using MonitorTools.ViewModels;
using MonitorTools.Views;

namespace MonitorTools;

public partial class App : Application
{
    private SingleInstance? _instance;
    private SettingsService? _settings;
    private MonitorService? _monitorService;
    private MainViewModel? _viewModel;
    private MainWindow? _window;
    private HotkeyService? _hotkeys;
    private TrayService? _tray;
    private TrayFlyout? _flyout;
    private bool _trayHintShown;
    private bool _exiting;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        DispatcherUnhandledException += OnUnhandledException;

        // ───── Komut satırı: arayüz açmadan çalış ve çık ─────
        var options = CliOptions.Parse(e.Args, out var parseError);
        if (options.HasCommand || parseError is not null)
        {
            var output = CliRunner.AttachConsole();
            var code = await CliRunner.RunAsync(options, parseError, output);
            output.Flush();
            Shutdown(code);
            return;
        }

        // ───── Tek örnek ─────
        // Güncellemeden sonra eski sürüm kapanırken kilidi bırakması beklenir.
        _instance = SingleInstance.TryAcquire(
            () => Dispatcher.BeginInvoke(ShowMainWindow),
            options.Updated ? TimeSpan.FromSeconds(15) : TimeSpan.Zero);
        if (_instance is null)
        {
            Shutdown(0);
            return;
        }

        UpdateService.CleanupPreviousVersion();

        _settings = new SettingsService();
        Loc.Instance.SetLanguage(_settings.Current.Language);
        ThemeManager.Apply(_settings.Current.Theme);

        _monitorService = new MonitorService();
        var services = new AppServices(_monitorService, _settings, new Dialogs());
        _viewModel = new MainViewModel(services);

        _window = new MainWindow { DataContext = _viewModel };
        MainWindow = _window;
        var hwnd = new WindowInteropHelper(_window).EnsureHandle();
        _window.DisplayEnvironmentChanged += _viewModel.OnDisplayEnvironmentChanged;
        _window.Closed += (_, _) => ExitApplication();
        _window.IsVisibleChanged += (_, _) =>
        {
            if (_window is { IsVisible: false } && !_exiting && !_trayHintShown && _viewModel.CloseToTray)
            {
                _trayHintShown = true;
                _tray?.Notify("Monitor Tools", Loc.T("TrayHint"));
            }
        };

        // ───── Kısayollar ─────
        _hotkeys = new HotkeyService(hwnd);
        _hotkeys.Pressed += binding => _ = _viewModel.ExecuteHotkeyAsync(binding);
        _viewModel.HotkeysChanged += RegisterHotkeys;
        _viewModel.ToggleWindowRequested += ToggleMainWindow;
        _viewModel.FlyoutRequested += ShowFlyout;
        _viewModel.RestartForUpdateRequested += () =>
        {
            _instance?.Release();
            ExitApplication();
        };
        RegisterHotkeys();

        // ───── Tepsi ─────
        _flyout = new TrayFlyout { DataContext = _viewModel };
        _flyout.OpenRequested += ShowMainWindow;
        _flyout.ExitRequested += ExitApplication;
        _tray = new TrayService();
        _tray.FlyoutRequested += ShowFlyout;
        _tray.OpenRequested += ShowMainWindow;

        if (!options.Tray)
            _window.Show();
        else
            _trayHintShown = true; // Windows ile başlarken balon gösterme

        await _viewModel.RefreshAsync();

        if (_settings.Current.Update.CheckOnStartup)
        {
            await _viewModel.CheckForUpdatesAsync(silent: true);
            if (_viewModel.AvailableUpdate is { } update && !_window.IsVisible)
                _tray.Notify("Monitor Tools", Loc.F("UpdateAvailable", update.Version));
        }
    }

    private void RegisterHotkeys()
    {
        if (_hotkeys is null || _viewModel is null || _settings is null)
            return;

        var failed = _hotkeys.Register(_settings.Current.Hotkeys);
        _viewModel.SetHotkeyConflicts(failed);
    }

    private void ShowMainWindow()
    {
        _flyout?.Hide();
        _window?.Reveal();
    }

    private void ToggleMainWindow()
    {
        if (_window is null)
            return;

        if (_window.IsVisible && _window.IsActive)
            _window.Hide();
        else
            _window.Reveal();
    }

    private void ShowFlyout()
    {
        if (_flyout is null)
            return;

        if (_flyout.IsVisible)
            _flyout.Hide();
        else
            _flyout.ShowNearTray();
    }

    private void ExitApplication()
    {
        if (_exiting)
            return;

        _exiting = true;
        if (_window is not null)
        {
            _window.AllowClose = true;
            _window.Close();
        }

        Shutdown();
    }

    private void OnUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        try
        {
            Directory.CreateDirectory(SettingsService.LocalDirectory);
            File.AppendAllText(Path.Combine(SettingsService.LocalDirectory, "error.log"),
                $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {e.Exception}{Environment.NewLine}{Environment.NewLine}");
        }
        catch (IOException)
        {
        }

        DialogWindow.Info("Monitor Tools", Loc.F("UnexpectedError", e.Exception.Message));
        e.Handled = true;
    }

    protected override void OnExit(ExitEventArgs e)
    {
        // Bekleyen yazmaları iptal et, ardından DestroyPhysicalMonitors ile handle'ları bırak.
        try
        {
            _settings?.Save();
        }
        catch (IOException)
        {
        }

        _viewModel?.Shutdown();
        _hotkeys?.Dispose();
        _tray?.Dispose();
        _monitorService?.Dispose();
        _instance?.Dispose();
        base.OnExit(e);
    }
}
