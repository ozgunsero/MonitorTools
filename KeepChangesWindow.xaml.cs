using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using MonitorTools.Native;

namespace MonitorTools;

/// <summary>
/// Çözünürlük / yenileme hızı değişikliğinden sonra gösterilen onay penceresi.
/// Süre dolana kadar onaylanmazsa (ör. ekran görüntü vermiyorsa) değişiklik geri alınır.
/// </summary>
public partial class KeepChangesWindow : Window
{
    private const int TimeoutSeconds = 15;

    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(1) };
    private int _remaining = TimeoutSeconds;

    public KeepChangesWindow(string message)
    {
        InitializeComponent();
        MessageText.Text = message;
        UpdateCountdown();

        _timer.Tick += (_, _) =>
        {
            if (--_remaining <= 0)
                Finish(false);
            else
                UpdateCountdown();
        };
        Loaded += (_, _) => _timer.Start();
        Closed += (_, _) => _timer.Stop();
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);

        var hwnd = new WindowInteropHelper(this).Handle;
        var enabled = 1;
        _ = NativeMethods.DwmSetWindowAttribute(hwnd, NativeMethods.DWMWA_USE_IMMERSIVE_DARK_MODE, ref enabled, sizeof(int));
    }

    private void UpdateCountdown() =>
        CountdownText.Text = $"Onaylamazsanız {_remaining} saniye içinde önceki ayara dönülecek.";

    private void OnKeep(object sender, RoutedEventArgs e) => Finish(true);

    private void OnRevert(object sender, RoutedEventArgs e) => Finish(false);

    private void Finish(bool keep)
    {
        _timer.Stop();
        DialogResult = keep;
    }
}
