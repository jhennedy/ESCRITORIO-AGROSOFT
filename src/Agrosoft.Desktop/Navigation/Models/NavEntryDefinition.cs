using Agrosoft.Core.Security;

namespace Agrosoft.Desktop.Navigation.Models;

/// <summary>Modos del menú lateral del prototipo: general o con un cultivo activo seleccionado.</summary>
[Flags]
public enum ModoNavegacion
{
    Ninguno = 0,
    General = 1,
    Cultivo = 2,
}

/// <summary>Entrada del menú lateral (NAV_GROUPS y DIRECT_NAV de Layout.tsx).</summary>
public sealed record NavEntryDefinition(
    string Clave,
    string Etiqueta,
    string IconoKey,
    PageKey Pagina,
    ModuloSistema? Modulo,
    ModoNavegacion Modos);
