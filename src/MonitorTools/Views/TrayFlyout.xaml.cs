using System.Windows;
using System.Windows.Input;
using MonitorTools.ViewModels;

namespace MonitorTools.Views;

/// <summary>Tepsi simgesine tıklanınca görev çubuğunun üstünde açılan hızlı panel.</summary>
public partial class TrayFlyout : Window
{
    public TrayFlyout()
    {
        InitializeComponent();
        Deactivated += (_, _) => Hide();
        PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape)
                Hide();
        };
    }

    public event Action? OpenRequested;
    public event Action? ExitRequested;

    /// <summary>Çalışma alanının sağ alt köşesine (görev çubuğunun üstüne) yerleştirip gösterir.</summary>
    public void ShowNearTray()
    {
        Show();
        UpdateLayout();
        var area = SystemParameters.WorkArea;
        Left = area.Right - ActualWidth - 4;
        Top = area.Bottom - ActualHeight - 4;
        Activate();
        Focus();
    }

    private void OnOpenClick(object sender, RoutedEventArgs e)
    {
        Hide();
        OpenRequested?.Invoke();
    }

    private void OnExitClick(object sender, RoutedEventArgs e)
    {
        Hide();
        ExitRequested?.Invoke();
    }

    private async void OnRescanClick(object sender, RoutedEventArgs e)
    {
        if (DataContext is MainViewModel vm)
            await vm.RefreshAsync();
    }
}
