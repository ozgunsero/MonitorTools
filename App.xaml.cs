using System.Windows;
using MonitorTools.Services;
using MonitorTools.ViewModels;

namespace MonitorTools;

public partial class App : Application
{
    private MonitorService? _monitorService;
    private MainViewModel? _mainViewModel;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        _monitorService = new MonitorService();
        _mainViewModel = new MainViewModel(_monitorService, Confirm, KeepDisplayChange);

        var window = new MainWindow { DataContext = _mainViewModel };
        window.Show();

        // Açılışta monitörleri tara ve mevcut değerleri oku.
        _ = _mainViewModel.RefreshAsync();
    }

    /// <summary>Geri alınamayan işlemler (sıfırlama, kapatma, özel kod) için onay penceresi.</summary>
    private static bool Confirm(string title, string message) =>
        MessageBox.Show(message, title, MessageBoxButton.OKCancel, MessageBoxImage.Warning, MessageBoxResult.Cancel)
        == MessageBoxResult.OK;

    /// <summary>Ekran modu değişikliğinden sonra 15 saniyelik "korunsun mu?" penceresi.</summary>
    private bool KeepDisplayChange(string message) =>
        new KeepChangesWindow(message) { Owner = MainWindow }.ShowDialog() == true;

    protected override void OnExit(ExitEventArgs e)
    {
        // Bekleyen yazmaları iptal et, ardından DestroyPhysicalMonitors ile handle'ları bırak.
        _mainViewModel?.Shutdown();
        _monitorService?.Dispose();
        base.OnExit(e);
    }
}
