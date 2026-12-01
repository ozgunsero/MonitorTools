using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media.Animation;
using MonitorTools.Localization;
using MonitorTools.Services;

namespace MonitorTools;

/// <summary>
/// Hakkında penceresi: tanıtım, kullanım, ipuçları, proje lisansı (Apache 2.0) ve üçüncü taraf
/// lisansları. Üçüncü taraf kartlarına tıklanınca lisans metni pencere içinde modal olarak açılır.
/// </summary>
public partial class AboutWindow : Window
{
    private ThirdPartyComponent? _shown;
    private IInputElement? _focusBeforeModal;

    public AboutWindow()
    {
        InitializeComponent();

        VersionText.Text = Loc.F("VersionN", AppInfo.VersionText);
        RepoText.Text = AppInfo.RepositoryUrl.Replace("https://", string.Empty);
        RuntimeText.Text = $"{RuntimeInformation.FrameworkDescription} · WPF · {RuntimeInformation.ProcessArchitecture} · " +
                           "dxva2.dll (DDC/CI) · user32.dll (DisplayConfig)";
        CopyrightText.Text = "Copyright © 2026 ozgunsero · Apache-2.0";

        UsageList.ItemsSource = AboutContent.Usage;
        TipsList.ItemsSource = AboutContent.Tips;
        ProjectLicenseBox.Text = Licensing.ProjectLicenseText;
        ComponentList.ItemsSource = Licensing.Components;

        PreviewKeyDown += OnPreviewKeyDown;
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        ThemeManager.ApplyTitleBar(this);
    }

    private static void OpenUrl(string url) => Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });

    private void OnRepoClick(object sender, RoutedEventArgs e) => OpenUrl(AppInfo.RepositoryUrl);

    private void OnShowLicenseTab(object sender, RoutedEventArgs e) => Tabs.SelectedItem = LicenseTab;

    private void OnClose(object sender, RoutedEventArgs e) => Close();

    // ───────────────────────────── Lisans modalı ─────────────────────────────

    private void OnComponentClick(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is ThirdPartyComponent component)
            ShowLicense(component);
    }

    private void ShowLicense(ThirdPartyComponent component)
    {
        _shown = component;
        _focusBeforeModal = Keyboard.FocusedElement;

        ModalTitle.Text = component.Name;
        ModalLicense.Text = component.License;
        ModalMeta.Text = $"{Loc.T("VersionLabel")} {component.Version} · {component.Copyright}";
        ModalText.Text = component.LicenseText;
        ModalText.ScrollToHome();
        ModalLinkText.Text = component.Url.Replace("https://", string.Empty);

        LicenseModal.Visibility = Visibility.Visible;

        // Kısa ölçek + saydamlık girişi (hareket azaltma açıksa anında görünür).
        if (SystemParameters.ClientAreaAnimation)
        {
            var duration = TimeSpan.FromMilliseconds(180);
            var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
            LicenseModal.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, duration));
            ModalScale.BeginAnimation(System.Windows.Media.ScaleTransform.ScaleXProperty, new DoubleAnimation(0.96, 1, duration) { EasingFunction = ease });
            ModalScale.BeginAnimation(System.Windows.Media.ScaleTransform.ScaleYProperty, new DoubleAnimation(0.96, 1, duration) { EasingFunction = ease });
        }

        // Odak modalın içine taşınır; Tab dolaşımı modal içinde kalır.
        Dispatcher.BeginInvoke(() => ModalCloseButton.Focus(), System.Windows.Threading.DispatcherPriority.Input);
        Tabs.IsEnabled = false;
    }

    private void CloseModal()
    {
        if (LicenseModal.Visibility != Visibility.Visible)
            return;

        LicenseModal.BeginAnimation(OpacityProperty, null);
        LicenseModal.Visibility = Visibility.Collapsed;
        Tabs.IsEnabled = true;
        _shown = null;
        (_focusBeforeModal as IInputElement)?.Focus();
    }

    private void OnModalClose(object sender, RoutedEventArgs e) => CloseModal();

    /// <summary>Karartılmış alana tıklamak modalı kapatır; panelin içi değil.</summary>
    private void OnBackdropClick(object sender, MouseButtonEventArgs e)
    {
        if (ReferenceEquals(e.OriginalSource, LicenseModal))
            CloseModal();
    }

    private void OnPanelClick(object sender, MouseButtonEventArgs e)
    {
        // Panel içindeki tıklamalar arka plana ulaşmasın.
    }

    private void OnModalLinkClick(object sender, RoutedEventArgs e)
    {
        if (_shown is not null)
            OpenUrl(_shown.Url);
    }

    private void OnCopyLicense(object sender, RoutedEventArgs e)
    {
        try
        {
            Clipboard.SetText(ModalText.Text);
        }
        catch (COMException)
        {
            // Pano başka bir uygulama tarafından kilitli olabilir.
        }
    }

    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape && LicenseModal.Visibility == Visibility.Visible)
        {
            e.Handled = true;
            CloseModal();
        }
    }
}
