using System.Windows;
using System.Windows.Interop;
using MonitorTools.Native;

namespace MonitorTools;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();

        // F1 → Hakkında / kullanım penceresi
        KeyDown += (_, e) =>
        {
            if (e.Key == System.Windows.Input.Key.F1)
            {
                e.Handled = true;
                ShowAbout();
            }
        };
    }

    private void OnAboutClick(object sender, RoutedEventArgs e) => ShowAbout();

    private void ShowAbout() => new AboutWindow { Owner = this }.ShowDialog();

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);

        // Başlık çubuğunu da karanlık temaya al (Windows 10 20H1+ / Windows 11).
        var hwnd = new WindowInteropHelper(this).Handle;
        var enabled = 1;
        _ = NativeMethods.DwmSetWindowAttribute(hwnd, NativeMethods.DWMWA_USE_IMMERSIVE_DARK_MODE, ref enabled, sizeof(int));
    }
}
