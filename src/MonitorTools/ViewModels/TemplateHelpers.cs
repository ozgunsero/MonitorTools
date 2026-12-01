using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;

namespace MonitorTools.ViewModels;

/// <summary>Özel kontroller listesinde kaydırıcı / açılır liste şablonunu seçer.</summary>
public sealed class CustomControlTemplateSelector : DataTemplateSelector
{
    public DataTemplate? RangeTemplate { get; set; }

    public DataTemplate? ChoiceTemplate { get; set; }

    public override DataTemplate? SelectTemplate(object item, DependencyObject container) => item switch
    {
        VcpRangeViewModel => RangeTemplate,
        VcpChoiceViewModel => ChoiceTemplate,
        _ => base.SelectTemplate(item, container),
    };
}

/// <summary>Tüm değerler true ise Visible.</summary>
public sealed class AllTrueToVisibilityConverter : IMultiValueConverter
{
    public static AllTrueToVisibilityConverter Instance { get; } = new();

    public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture) =>
        values.All(v => v is true) ? Visibility.Visible : Visibility.Collapsed;

    public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

/// <summary>Tüm değerler false ise Visible (ör. "bu monitörde güç/sıfırlama yok" notu).</summary>
public sealed class AllFalseToVisibilityConverter : IMultiValueConverter
{
    public static AllFalseToVisibilityConverter Instance { get; } = new();

    public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture) =>
        values.All(v => v is false) ? Visibility.Visible : Visibility.Collapsed;

    public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
