using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using MonitorTools.Native;

namespace MonitorTools;

public partial class AboutWindow : Window
{
    public AboutWindow()
    {
        InitializeComponent();

        var version = Assembly.GetExecutingAssembly().GetName().Version;
        VersionText.Text = version is null ? string.Empty : $"Sürüm {version.Major}.{version.Minor}.{version.Build}";
        RuntimeText.Text = $"{RuntimeInformation.FrameworkDescription} · WPF · {RuntimeInformation.ProcessArchitecture} · " +
                           "dxva2.dll (DDC/CI) · user32.dll (monitör tarama)";
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);

        var hwnd = new WindowInteropHelper(this).Handle;
        var enabled = 1;
        _ = NativeMethods.DwmSetWindowAttribute(hwnd, NativeMethods.DWMWA_USE_IMMERSIVE_DARK_MODE, ref enabled, sizeof(int));
    }

    private void OnClose(object sender, RoutedEventArgs e) => Close();
}
