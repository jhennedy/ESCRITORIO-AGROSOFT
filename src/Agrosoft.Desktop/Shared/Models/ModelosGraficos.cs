namespace Agrosoft.Desktop.Shared.Models;

// Modelos de datos para los controles de gráficas (Controls/Charts). No dependen de WPF:
// los colores se expresan como texto hexadecimal (#RRGGBB) y el control los convierte.

/// <summary>Porción de una gráfica de anillo.</summary>
public sealed record SegmentoGrafico(string Nombre, double Valor, string ColorHex);

/// <summary>Serie de una gráfica de barras apiladas (en el orden en que se apilan, de abajo hacia arriba).</summary>
public sealed record SerieGrafico(string Nombre, string ColorHex);

/// <summary>Categoría del eje X con un valor por cada serie.</summary>
public sealed record CategoriaGrafico(string Etiqueta, IReadOnlyList<double> Valores);
