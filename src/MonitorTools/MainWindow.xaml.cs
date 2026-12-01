using System.ComponentModel;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using MonitorTools.Native;
using MonitorTools.Services;
using MonitorTools.ViewModels;

namespace MonitorTools;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();

        // F1 → Hakkında / kullanım penceresi
        KeyDown += (_, e) =>
        {
            if (e.Key == Key.F1)
            {
                e.Handled = true;
                ShowAbout();
            }
        };
    }

    /// <summary>true olduğunda kapatma gerçekten kapatır (tepsi menüsünden "Çık").</summary>
    public bool AllowClose { get; set; }

    /// <summary>Monitör takma/çıkarma, çözünürlük değişimi.</summary>
    public event Action? DisplayEnvironmentChanged;

    private MainViewModel? ViewModel => DataContext as MainViewModel;

    private void OnAboutClick(object sender, RoutedEventArgs e) => ShowAbout();

    public void ShowAbout() => new AboutWindow { Owner = IsVisible ? this : null }.ShowDialog();

    private void OnSaveToken(object sender, RoutedEventArgs e)
    {
        ViewModel?.SetToken(TokenBox.Password);
        TokenBox.Clear();
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        ThemeManager.ApplyTitleBar(this);
        HwndSource.FromHwnd(new WindowInteropHelper(this).Handle)?.AddHook(WndProc);
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == NativeMethods.WM_DISPLAYCHANGE
            || (msg == NativeMethods.WM_DEVICECHANGE && wParam.ToInt32() == NativeMethods.DBT_DEVNODES_CHANGED))
        {
            DisplayEnvironmentChanged?.Invoke();
        }

        return IntPtr.Zero;
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        // Tepsiye küçült: pencere gizlenir, kısayollar ve otomasyon çalışmaya devam eder.
        if (!AllowClose && ViewModel?.CloseToTray == true)
        {
            e.Cancel = true;
            Hide();
            return;
        }

        base.OnClosing(e);
    }

    /// <summary>Pencereyi öne getirir (tepsiden ya da ikinci örnekten gelen istek).</summary>
    public void Reveal()
    {
        Show();
        if (WindowState == WindowState.Minimized)
            WindowState = WindowState.Normal;
        Activate();
        Topmost = true;
        Topmost = false;
        Focus();
    }
}
