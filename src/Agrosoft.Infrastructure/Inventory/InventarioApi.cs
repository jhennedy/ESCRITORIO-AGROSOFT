using System.Globalization;
using Agrosoft.Core.Common;
using Agrosoft.Core.Inventory;
using Agrosoft.Infrastructure.Api;
using Agrosoft.Infrastructure.Api.Dtos;

namespace Agrosoft.Infrastructure.Inventory;

/// <summary>
/// Catálogos del inventario en el servidor (categorías, proveedores y almacenes), para traducir los nombres que usa el
/// escritorio a los identificadores que exige la API y viceversa.
/// </summary>
internal sealed class CatalogosApi
{
    private CatalogosApi(IReadOnlyList<CategoriaApiDto> categorias, IReadOnlyList<ProveedorApiDto> proveedores, IReadOnlyList<AlmacenApiDto> almacenes)
    {
        Categorias = categorias.Where(c => !string.IsNullOrEmpty(c.Id)).ToList();
        Proveedores = proveedores.Where(p => !string.IsNullOrEmpty(p.Id)).ToList();
        Almacenes = almacenes.Where(a => !string.IsNullOrEmpty(a.Id)).ToList();
    }

    public IReadOnlyList<CategoriaApiDto> Categorias { get; }

    public IReadOnlyList<ProveedorApiDto> Proveedores { get; }

    public IReadOnlyList<AlmacenApiDto> Almacenes { get; }

    public static async Task<CatalogosApi> CargarAsync(IApiClient api, CancellationToken cancellationToken)
    {
        var categorias = api.GetAsync<List<CategoriaApiDto>>(ApiEndpoints.Categorias, cancellationToken);
        var proveedores = api.GetAsync<List<ProveedorApiDto>>(ApiEndpoints.Proveedores, cancellationToken);
        var almacenes = api.GetAsync<List<AlmacenApiDto>>(ApiEndpoints.Almacenes, cancellationToken);
        await Task.WhenAll(categorias, proveedores, almacenes);
        return new CatalogosApi(categorias.Result, proveedores.Result, almacenes.Result);
    }

    public string NombreCategoria(string? id) => Categorias.FirstOrDefault(c => c.Id == id)?.Nombre ?? string.Empty;

    public string NombreProveedor(string? id) => Proveedores.FirstOrDefault(p => p.Id == id)?.Nombre ?? string.Empty;

    public string NombreAlmacen(string? id) => Almacenes.FirstOrDefault(a => a.Id == id)?.Nombre ?? string.Empty;

    public int IdCategoria(string nombre) =>
        Buscar(Categorias.Select(c => (c.Id, c.Nombre)), nombre, "la categoría", "Categorías");

    public int IdProveedor(string nombre) =>
        Buscar(Proveedores.Select(p => (p.Id, p.Nombre)), nombre, "el proveedor", "Proveedores");

    public int IdAlmacen(string nombre) =>
        Buscar(Almacenes.Select(a => (a.Id, a.Nombre)), nombre, "el almacén", "Almacenes");

    public int? IdAlmacenOpcional(string? nombre) => string.IsNullOrWhiteSpace(nombre) ? null : IdAlmacen(nombre);

    private static int Buscar(IEnumerable<(string? Id, string? Nombre)> entradas, string nombre, string registro, string pestana)
    {
        if (string.IsNullOrWhiteSpace(nombre))
        {
            throw new ServicioDatosException(ErroresDatos.Invalido($"Selecciona {registro}. El servidor lo exige."));
        }

        var entrada = entradas.FirstOrDefault(e => string.Equals(e.Nombre?.Trim(), nombre.Trim(), StringComparison.CurrentCultureIgnoreCase));
        return entrada.Id is { } id && int.TryParse(id, NumberStyles.None, CultureInfo.InvariantCulture, out var numero)
            ? numero
            : throw new ServicioDatosException(ErroresDatos.Invalido(
                $"«{nombre}» no está registrado en el servidor. Regístralo primero en Inventario › Catálogos › {pestana}."));
    }
}

/// <summary>Conversión entre <see cref="ItemInventario"/> y el insumo del backend.</summary>
internal static class InsumoMapper
{
    public static ItemInventario? Mapear(InsumoApiDto dto, CatalogosApi catalogos)
    {
        if (string.IsNullOrEmpty(dto.Id))
        {
            return null;
        }

        var tipo = LeerTipo(dto.TipoInsumo);
        var stockUso = dto.StockUso ?? 0;
        var reservado = dto.StockReservado ?? 0;
        var minimo = dto.StockMinimo ?? 0;
        var esHerramienta = tipo != TipoItem.Insumo;
        var costoAdquisicion = dto.CostoAdquisicion ?? 0;
        var cantidad = dto.StockPresentacion ?? 0;
        return new ItemInventario(
            dto.Id,
            dto.Nombre ?? string.Empty,
            tipo,
            catalogos.NombreCategoria(dto.CategoriaId),
            catalogos.NombreProveedor(dto.ProveedorId),
            catalogos.NombreAlmacen(dto.AlmacenId),
            dto.TipoMateria ?? string.Empty,
            LeerEstado(dto.Estado, tipo, stockUso - reservado, minimo),
            dto.Descripcion ?? string.Empty,
            dto.PresentacionTipo ?? string.Empty,
            dto.PresentacionCantidad ?? 1,
            dto.PresentacionUnidad ?? string.Empty,
            dto.UnidadUso ?? string.Empty,
            dto.FactorConversionUso is > 0 and var f ? f : 1,
            dto.StockPresentacion ?? 0,
            stockUso,
            reservado,
            minimo,
            dto.PrecioUnitarioPresentacion ?? 0,
            esHerramienta ? Fecha(dto.FechaAdquisicion) : null,
            esHerramienta ? costoAdquisicion : null,
            esHerramienta ? dto.ValorResidual : null,
            esHerramienta && dto.VidaUtilHoras is > 0 ? dto.VidaUtilHoras : null,
            dto.HorasUsadas,
            esHerramienta ? (cantidad > 0 ? Math.Round(costoAdquisicion / (decimal)cantidad, 2) : costoAdquisicion) : dto.PrecioUnitarioUso,
            esHerramienta && dto.VidaUtilHoras is > 0,
            Fecha(dto.FechaUltimoMantenimiento),
            Fecha(dto.FechaBaja));
    }

    public static GuardarInsumoRequestDto Cuerpo(ItemInventario item, CatalogosApi catalogos)
    {
        var esInsumo = item.EsInsumo;
        return new GuardarInsumoRequestDto(
            item.Nombre.Trim(),
            item.Descripcion?.Trim() ?? string.Empty,
            Texto(item.Presentacion, "Unidad"),
            item.CantidadPresentacion > 0 ? item.CantidadPresentacion : 1,
            Texto(item.UnidadPresentacion, "und"),
            Texto(item.UnidadUso, "und"),
            Texto(item.TipoMaterial, "No aplica"),
            item.FactorConversion > 0 ? item.FactorConversion : 1,
            Math.Max(0, item.StockPresentaciones),
            Math.Max(0, item.Minimo),
            Math.Max(0, item.PrecioPresentacion),
            esInsumo ? null : item.CostoAdquisicion,
            esInsumo ? null : item.ValorResidual,
            esInsumo || item.VidaUtilHoras is null ? null : (int)Math.Round(item.VidaUtilHoras.Value),
            item.HorasUsadas is { } horas ? (int)Math.Round(horas) : null,
            catalogos.IdCategoria(item.Categoria),
            catalogos.IdAlmacen(item.Almacen),
            catalogos.IdProveedor(item.Proveedor),
            CodigoTipo(item.Tipo, item.Categoria),
            CodigoEstado(item.Estado),
            esInsumo || item.FechaAdquisicion is not { } adquirida ? null : TextoFecha(adquirida),
            item.FechaMantenimiento is { } mantenimiento ? TextoFecha(mantenimiento) : null,
            item.FechaBaja is { } baja ? TextoFecha(baja) : null);
    }

    /// <summary>HERRAMIENTA → herramienta; MAQUINARIA → activo; el resto son insumos.</summary>
    public static TipoItem LeerTipo(string? tipo) => (tipo ?? string.Empty).ToUpperInvariant() switch
    {
        "HERRAMIENTA" => TipoItem.Herramienta,
        "MAQUINARIA" => TipoItem.Activo,
        _ => TipoItem.Insumo,
    };

    /// <summary>
    /// El escritorio no distingue fertilizante, pesticida… (lo dice la categoría): el tipo del backend se deduce del
    /// nombre de la categoría, o OTRO si no coincide con ninguno.
    /// </summary>
    public static string CodigoTipo(TipoItem tipo, string categoria)
    {
        if (tipo == TipoItem.Herramienta)
        {
            return "HERRAMIENTA";
        }

        if (tipo == TipoItem.Activo)
        {
            return "MAQUINARIA";
        }

        var c = (categoria ?? string.Empty).ToLowerInvariant();
        return c switch
        {
            _ when c.Contains("fertiliz", StringComparison.Ordinal) || c.Contains("abono", StringComparison.Ordinal) => "FERTILIZANTE",
            _ when c.Contains("herbicid", StringComparison.Ordinal) => "HERBICIDA",
            _ when c.Contains("semilla", StringComparison.Ordinal) => "SEMILLA",
            _ when c.Contains("pestic", StringComparison.Ordinal) || c.Contains("insectic", StringComparison.Ordinal)
                   || c.Contains("fungic", StringComparison.Ordinal) || c.Contains("agroqu", StringComparison.Ordinal) => "PESTICIDA",
            _ => "OTRO",
        };
    }

    public static string CodigoEstado(EstadoItem estado) => estado switch
    {
        EstadoItem.Inactivo => "INACTIVO",
        EstadoItem.DeBaja => "DADO_DE_BAJA",
        EstadoItem.Mantenimiento => "MANTENIMIENTO",
        // Agotado y Bajo stock se deducen del stock al leer: el backend nunca los fija solo, así que se guardan como ACTIVO.
        _ => "ACTIVO",
    };

    /// <summary>ACTIVO de un insumo se muestra como Disponible, Bajo stock o Agotado según lo disponible.</summary>
    public static EstadoItem LeerEstado(string? estado, TipoItem tipo, double disponible, double minimo) => (estado ?? string.Empty).ToUpperInvariant() switch
    {
        "INACTIVO" => EstadoItem.Inactivo,
        "DADO_DE_BAJA" => EstadoItem.DeBaja,
        "MANTENIMIENTO" => EstadoItem.Mantenimiento,
        "AGOTADO" => EstadoItem.Agotado,
        _ when tipo != TipoItem.Insumo => EstadoItem.Disponible,
        _ when disponible <= 0 => EstadoItem.Agotado,
        _ when disponible <= minimo => EstadoItem.BajoStock,
        _ => EstadoItem.Disponible,
    };

    /// <summary>Acepta "2026-01-15" o una fecha ISO completa.</summary>
    public static DateOnly? Fecha(string? valor)
    {
        if (string.IsNullOrWhiteSpace(valor))
        {
            return null;
        }

        if (DateOnly.TryParseExact(valor, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var fecha))
        {
            return fecha;
        }

        return DateTimeOffset.TryParse(valor, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var instante)
            ? DateOnly.FromDateTime(instante.LocalDateTime)
            : null;
    }

    public static string TextoFecha(DateOnly fecha) => fecha.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    public static int LeerId(string? id, string registro) =>
        int.TryParse(id, NumberStyles.None, CultureInfo.InvariantCulture, out var numero) && numero > 0
            ? numero
            : throw new ServicioDatosException(ErroresDatos.Invalido($"El identificador del {registro} no es válido para el servidor."));

    public static bool EsId(string? id) =>
        int.TryParse(id, NumberStyles.None, CultureInfo.InvariantCulture, out var numero) && numero > 0;

    private static string Texto(string? valor, string porDefecto) => string.IsNullOrWhiteSpace(valor) ? porDefecto : valor.Trim();
}
