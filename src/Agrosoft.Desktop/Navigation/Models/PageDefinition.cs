using Agrosoft.Core.Security;

namespace Agrosoft.Desktop.Navigation.Models;

/// <summary>Metadatos de una página: título (PAGE_LABELS), módulo de permisos (PAGE_MODULE) e ícono.</summary>
/// <param name="Clave">Identificador de la página.</param>
/// <param name="Titulo">Título mostrado en la barra superior.</param>
/// <param name="Modulo">Módulo que controla su visibilidad; null si es accesible para cualquier usuario autenticado.</param>
/// <param name="IconoKey">Clave del ícono Lucide en Themes/Icons.xaml (sin el prefijo "Icon.").</param>
/// <param name="Descripcion">Resumen funcional del módulo.</param>
/// <param name="PaginaDelMenu">Opción del menú lateral que queda resaltada al mostrar esta página (null = la propia).</param>
public sealed record PageDefinition(
    PageKey Clave,
    string Titulo,
    ModuloSistema? Modulo,
    string IconoKey,
    string Descripcion,
    PageKey? PaginaDelMenu = null)
{
    public PageKey OpcionDelMenu => PaginaDelMenu ?? Clave;
}
