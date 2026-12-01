using System.Windows;
using MonitorTools.Localization;
using MonitorTools.Services;

namespace MonitorTools.Views;

/// <summary>Temaya uyan onay / metin girişi / bilgi penceresi (MessageBox yerine).</summary>
public partial class DialogWindow : Window
{
    private DialogWindow(string title, string message, string confirmText, string? cancelText, bool danger, bool info)
    {
        InitializeComponent();
        Title = title;
        HeaderText.Text = title;
        MessageText.Text = message;
        MessageText.Visibility = string.IsNullOrEmpty(message) ? Visibility.Collapsed : Visibility.Visible;
        ConfirmButton.Content = confirmText;

        if (cancelText is null)
        {
            CancelButton.Visibility = Visibility.Collapsed;
            ConfirmButton.IsDefault = true;
            ConfirmButton.IsCancel = true;
        }
        else
        {
            CancelButton.Content = cancelText;
        }

        if (danger)
        {
            // Yıkıcı işlemde Enter iptal etsin; onay bilinçli bir tıklama olsun.
            ConfirmButton.Style = (Style)FindResource("DangerButton");
            CancelButton.IsDefault = true;
            IconHost.SetResourceReference(BackgroundProperty, "ErrorSoftBrush");
            IconGlyph.SetResourceReference(ForegroundProperty, "ErrorBrush");
            IconGlyph.Text = "";
        }
        else if (!info)
        {
            ConfirmButton.IsDefault = true;
            IconGlyph.Text = "";
        }

        Loaded += (_, _) => (InputBox.Visibility == Visibility.Visible ? (UIElement)InputBox : danger ? CancelButton : ConfirmButton).Focus();
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        ThemeManager.ApplyTitleBar(this);
    }

    private void OnConfirm(object sender, RoutedEventArgs e) => DialogResult = true;

    private void OnCancel(object sender, RoutedEventArgs e) => DialogResult = false;

    private static Window? ActiveOwner() =>
        Application.Current?.Windows.OfType<Window>().FirstOrDefault(w => w.IsActive && w.IsVisible)
        ?? (Application.Current?.MainWindow is { IsVisible: true } main ? main : null);

    public static bool Confirm(string title, string message, string? confirmText, bool danger)
    {
        var dialog = new DialogWindow(title, message, confirmText ?? Loc.T("Ok"), Loc.T("Cancel"), danger, info: false);
        return ShowWithOwner(dialog);
    }

    public static string? Prompt(string title, string label, string initial)
    {
        var dialog = new DialogWindow(title, string.Empty, Loc.T("Save"), Loc.T("Cancel"), danger: false, info: false);
        dialog.InputLabel.Text = label;
        dialog.InputLabel.Visibility = Visibility.Visible;
        dialog.InputBox.Visibility = Visibility.Visible;
        dialog.InputBox.Text = initial;
        dialog.InputBox.SelectAll();
        dialog.IconGlyph.Text = "";
        return ShowWithOwner(dialog) ? dialog.InputBox.Text : null;
    }

    public static void Info(string title, string message)
    {
        var dialog = new DialogWindow(title, message, Loc.T("Ok"), null, danger: false, info: true);
        ShowWithOwner(dialog);
    }

    private static bool ShowWithOwner(DialogWindow dialog)
    {
        var owner = ActiveOwner();
        if (owner is not null)
            dialog.Owner = owner;
        else
            dialog.WindowStartupLocation = WindowStartupLocation.CenterScreen;
        return dialog.ShowDialog() == true;
    }
}

/// <summary><see cref="IDialogs"/>'un WPF uygulaması.</summary>
public sealed class Dialogs : IDialogs
{
    public bool Confirm(string title, string message, string? confirmText = null, bool danger = false) =>
        DialogWindow.Confirm(title, message, confirmText, danger);

    public bool KeepDisplayChange(string message)
    {
        var window = new KeepChangesWindow(message);
        if (Application.Current?.MainWindow is { IsVisible: true } main)
            window.Owner = main;
        else
            window.WindowStartupLocation = WindowStartupLocation.CenterScreen;
        return window.ShowDialog() == true;
    }

    public string? Prompt(string title, string label, string initial = "") => DialogWindow.Prompt(title, label, initial);

    public void Info(string title, string message) => DialogWindow.Info(title, message);

    public string? SaveFile(string defaultName, string filter)
    {
        var dialog = new Microsoft.Win32.SaveFileDialog { FileName = defaultName, Filter = filter, AddExtension = true };
        return dialog.ShowDialog() == true ? dialog.FileName : null;
    }
}
