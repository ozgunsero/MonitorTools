using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using MonitorTools.Localization;
using MonitorTools.ViewModels;

namespace MonitorTools.Views;

/// <summary>
/// Kısayol yakalama kutusu: odaklanıp tuş kombinasyonuna basılır (Ctrl/Alt/Shift/Win + tuş).
/// Backspace / Delete kısayolu temizler. DataContext bir <see cref="HotkeyViewModel"/> olmalıdır.
/// </summary>
public sealed class HotkeyBox : TextBox
{
    private HotkeyViewModel? _bound;

    public HotkeyBox()
    {
        // Alt sınıf, TextBox'ın örtük stilini kendiliğinden almaz.
        SetResourceReference(StyleProperty, typeof(TextBox));
        IsReadOnly = true;
        IsReadOnlyCaretVisible = false;
        Cursor = Cursors.Hand;
        DataContextChanged += (_, _) => Bind();
        GotKeyboardFocus += (_, _) => UpdateText(capturing: true);
        LostKeyboardFocus += (_, _) => UpdateText(capturing: false);
        ToolTip = Loc.T("HotkeyBoxTip");
    }

    private void Bind()
    {
        if (_bound is not null)
            _bound.PropertyChanged -= OnModelChanged;
        _bound = DataContext as HotkeyViewModel;
        if (_bound is not null)
            _bound.PropertyChanged += OnModelChanged;
        UpdateText(IsKeyboardFocused);
    }

    private void OnModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(HotkeyViewModel.Gesture))
            UpdateText(IsKeyboardFocused);
    }

    private void UpdateText(bool capturing)
    {
        var gesture = _bound?.Gesture;
        Text = string.IsNullOrEmpty(gesture)
            ? (capturing ? Loc.T("HotkeyPress") : Loc.T("HotkeyNone"))
            : gesture;
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        var key = e.Key == Key.System ? e.SystemKey : e.Key;

        // Tab ile odak dolaşımı bozulmasın.
        if (key == Key.Tab && Keyboard.Modifiers == ModifierKeys.None)
        {
            base.OnPreviewKeyDown(e);
            return;
        }

        e.Handled = true;
        if (_bound is null)
            return;

        if (key is Key.Back or Key.Delete && Keyboard.Modifiers == ModifierKeys.None)
        {
            _bound.SetGesture(ModifierKeys.None, Key.None);
            return;
        }

        if (key is Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt or Key.LeftShift or Key.RightShift
            or Key.LWin or Key.RWin or Key.Escape)
        {
            return;
        }

        var modifiers = Keyboard.Modifiers;
        if (Keyboard.IsKeyDown(Key.LWin) || Keyboard.IsKeyDown(Key.RWin))
            modifiers |= ModifierKeys.Windows;

        // İşlev tuşları dışında en az bir değiştirici iste: tek harf kısayolu yazmayı bozar.
        var isFunctionKey = key is >= Key.F1 and <= Key.F24;
        if (modifiers == ModifierKeys.None && !isFunctionKey)
            return;

        _bound.SetGesture(modifiers, key);
    }

    protected override void OnMouseUp(MouseButtonEventArgs e)
    {
        base.OnMouseUp(e);
        Focus();
    }
}
