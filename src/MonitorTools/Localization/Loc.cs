using System.ComponentModel;
using System.Globalization;
using System.Windows.Data;
using System.Windows.Markup;

namespace MonitorTools.Localization;

/// <summary>
/// Çalışma anında değiştirilebilen arayüz dili. XAML'de <c>{l:T Anahtar}</c>,
/// kodda <see cref="T"/> / <see cref="F"/> ile kullanılır.
/// </summary>
public sealed class Loc : INotifyPropertyChanged
{
    public static Loc Instance { get; } = new();

    public static IReadOnlyList<LanguageOption> Languages { get; } =
    [
        new("tr", "Türkçe"),
        new("en", "English"),
    ];

    private Loc() { }

    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>Dil değiştikten sonra (bağlamalar güncellendikten sonra) tetiklenir.</summary>
    public event Action? LanguageChanged;

    public string Language { get; private set; } = "tr";

    public bool IsEnglish => Language == "en";

    public string this[string key] => Strings.Get(key, IsEnglish);

    public static string T(string key) => Instance[key];

    public static string F(string key, params object?[] args) =>
        string.Format(CultureInfo.CurrentCulture, T(key), args);

    /// <summary>İki dilli bir metinden etkin dile uygun olanı seçer.</summary>
    public static string Pick(string tr, string en) => Instance.IsEnglish ? en : tr;

    public void SetLanguage(string? language)
    {
        var normalized = language == "en" ? "en" : "tr";
        if (normalized == Language)
            return;

        Language = normalized;
        var culture = CultureInfo.GetCultureInfo(normalized == "en" ? "en-US" : "tr-TR");
        CultureInfo.CurrentUICulture = culture;
        CultureInfo.DefaultThreadCurrentUICulture = culture;

        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs("Item[]"));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Language)));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsEnglish)));
        LanguageChanged?.Invoke();
    }
}

public sealed record LanguageOption(string Code, string Name)
{
    public override string ToString() => Name;
}

/// <summary>XAML: <c>Text="{l:T Brightness}"</c> — dil değişince kendiliğinden güncellenir.</summary>
[MarkupExtensionReturnType(typeof(object))]
public sealed class TExtension : MarkupExtension
{
    public TExtension() { }

    public TExtension(string key) => Key = key;

    [ConstructorArgument("key")]
    public string Key { get; set; } = string.Empty;

    public override object ProvideValue(IServiceProvider serviceProvider) =>
        new Binding($"[{Key}]") { Source = Loc.Instance, Mode = BindingMode.OneWay }.ProvideValue(serviceProvider);
}
