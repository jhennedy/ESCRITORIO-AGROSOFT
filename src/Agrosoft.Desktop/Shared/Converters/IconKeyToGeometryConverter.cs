using System.Globalization;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows;

namespace Agrosoft.Desktop.Shared.Converters;

/// <summary>
/// Convierte la clave de un ícono (por ejemplo "Map") en la geometría "Icon.Map" de Themes/Icons.xaml.
/// Así los ViewModels no dependen de tipos de WPF.
/// </summary>
public sealed class IconKeyToGeometryConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is string clave && !string.IsNullOrWhiteSpace(clave)
            ? Application.Current?.TryFindResource($"Icon.{clave}") as Geometry
            : null;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
