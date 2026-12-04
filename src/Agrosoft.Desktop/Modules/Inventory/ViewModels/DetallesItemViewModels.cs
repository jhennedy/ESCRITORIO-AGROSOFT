using Agrosoft.Core.Auth;
using Agrosoft.Core.Common;
using Agrosoft.Core.Inventory;
using Agrosoft.Core.Security;
using Agrosoft.Desktop.Navigation.Models;
using Agrosoft.Desktop.Navigation.Services;
using Agrosoft.Desktop.Shared;
using Agrosoft.Desktop.Shared.Services;
using Agrosoft.Desktop.Shared.ViewModels;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Agrosoft.Desktop.Modules.Inventory.ViewModels;

/// <summary>Base de los detalles de insumo y herramienta: carga el ítem (o el primero de su tipo) y los permisos.</summary>
public abstract partial class DetalleItemViewModel : PageViewModel
{
    protected DetalleItemViewModel(
        PageKey pagina,
        IInventarioService inventario,
        ISessionService sesion,
        IPermissionService permisos,
        INavigationService navegacion,
        IOrigenDatos? origenDatos = null)
        : base(PageCatalog.Obtener(pagina))
    {
        ArgumentNullException.ThrowIfNull(sesion);
        ArgumentNullException.ThrowIfNull(permisos);
        Inventario = inventario;
        Navegacion = navegacion;
        DatosLocales = origenDatos?.EsSimulado(typeof(IInventarioService)) ?? true;
        var rol = sesion.SesionActual?.Usuario.Rol;
        PuedeEditar = rol is { } e && permisos.Puede(e, ModuloSistema.Inventario, AccionPermiso.Editar);
        PuedeCrear = rol is { } c && permisos.Puede(c, ModuloSistema.Inventario, AccionPermiso.Crear);
    }

    protected IInventarioService Inventario { get; }

    protected INavigationService Navegacion { get; }

    /// <summary>true en modo simulado: se muestran las filas de ejemplo del prototipo.</summary>
    protected bool DatosLocales { get; }

    public bool PuedeEditar { get; }

    public bool PuedeCrear { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Estado))]
    public partial ItemInventario? Item { get; protected set; }

    /// <summary>Insignia junto al nombre: "Activo" (como el prototipo), o "Inactivo" / "De baja" si corresponde.</summary>
    public Shared.Controls.EstiloInsignia Estado => TextosInventario.EstiloEstado(Item?.Estado switch
    {
        EstadoItem.Inactivo => "Inactivo",
        EstadoItem.DeBaja => "De baja",
        _ => "Activo",
    });

    /// <summary>Insumo (true) o herramienta (false) que muestra esta página.</summary>
    protected abstract bool BuscaInsumo { get; }

    public override async Task CargarAsync(CancellationToken cancellationToken = default)
    {
        // Igual que el prototipo: si el ítem no es del tipo de la página, se muestra el primero de ese tipo.
        var item = Parametro is string id ? await Inventario.ObtenerItemAsync(id, cancellationToken) : null;
        if (item is null || item.EsInsumo != BuscaInsumo)
        {
            item = (await Inventario.ObtenerItemsAsync(cancellationToken)).FirstOrDefault(i => i.EsInsumo == BuscaInsumo);
        }

        if (item is not null)
        {
            Item = item;
            Construir(item);
        }
    }

    protected abstract void Construir(ItemInventario item);

    [RelayCommand]
    private void Editar()
    {
        if (PuedeEditar && Item is not null)
        {
            Navegacion.NavegarA(PageKey.RegistrarInsumo, Item.Id);
        }
    }

    protected static string Num(double valor, int decimales = 0) => FormatoCo.Numero(valor, 0, decimales);

    protected static string Moneda(double valor) => FormatoCo.Moneda((decimal)valor);
}

/// <summary>
/// Detalle de insumo (SupplyDetail de Inventario.tsx): indicadores, kárdex, reservas activas, barra de stock
/// y presentación y conversión. El kárdex y las reservas son las filas de ejemplo del prototipo.
/// </summary>
public sealed partial class DetalleInsumoViewModel(
    IInventarioService inventario,
    ISessionService sesion,
    IPermissionService permisos,
    INavigationService navegacion,
    IMovimientosInventarioService? movimientos = null,
    IReservasInventarioService? reservas = null,
    IOrigenDatos? origenDatos = null)
    : DetalleItemViewModel(PageKey.DetalleInsumo, inventario, sesion, permisos, navegacion, origenDatos)
{
    /// <summary>Con datos reales el kárdex y las reservas se leen del servidor.</summary>
    public override async Task CargarAsync(CancellationToken cancellationToken = default)
    {
        await base.CargarAsync(cancellationToken);
        if (DatosLocales || Item is not { } item)
        {
            return;
        }

        if (movimientos is not null)
        {
            Kardex = (await movimientos.ObtenerMovimientosAsync(item.Id, cancellationToken))
                .Select(m => FilaKardex(m, item))
                .ToList();
        }

        if (reservas is not null)
        {
            Reservas = (await reservas.ObtenerReservasInsumosAsync(cancellationToken))
                .Where(r => r.ItemId == item.Id)
                .Select(r => new[] { r.Actividad, $"{Num(r.Reservado)} {r.Unidad}", FormatoCo.Fecha(r.Fecha), r.Estado == "En uso" ? "En uso" : "Activa" })
                .ToList();
        }
    }

    /// <summary>Fecha, tipo, cantidad con signo y motivo, y ruta entre almacenes, como las filas del prototipo.</summary>
    internal static string[] FilaKardex(RegistroMovimiento m, ItemInventario item)
    {
        var presentacion = item.Presentacion.ToLowerInvariant();
        var (tipo, signo) = m.Tipo switch
        {
            TipoMovimientoInventario.Salida => ("Salida", "- "),
            TipoMovimientoInventario.Ajuste => ("Ajuste", "= "),
            TipoMovimientoInventario.Traslado => ("Traslado", string.Empty),
            _ => ("Entrada", "+ "),
        };
        var cantidad = $"{signo}{Num(m.Presentaciones, 2)} {presentacion}{(m.Presentaciones == 1 ? string.Empty : "s")}";
        var motivo = string.IsNullOrWhiteSpace(m.Descripcion) ? cantidad : $"{cantidad} · {m.Descripcion}";
        var ruta = (m.AlmacenOrigen, m.AlmacenDestino) switch
        {
            ({ Length: > 0 } o, { Length: > 0 } d) when o != d => $"{o} → {d}",
            ({ Length: > 0 } o, _) => o,
            (_, { Length: > 0 } d) => d,
            _ => item.Almacen,
        };
        return [m.Fecha == DateTime.MinValue ? "—" : m.Fecha.ToString("dd/MM/yyyy", FormatoCo.Cultura), tipo, motivo, ruta];
    }

    protected override bool BuscaInsumo => true;

    [ObservableProperty] public partial string Subtitulo { get; private set; } = string.Empty;

    [ObservableProperty] public partial string Stock { get; private set; } = string.Empty;

    [ObservableProperty] public partial string Disponible { get; private set; } = string.Empty;

    [ObservableProperty] public partial string PrecioUso { get; private set; } = string.Empty;

    [ObservableProperty] public partial string Valor { get; private set; } = string.Empty;

    /// <summary>Proporción disponible / stock para la barra verde (el resto es ámbar).</summary>
    [ObservableProperty] public partial double ProporcionDisponible { get; private set; }

    [ObservableProperty] public partial string TextoBarra { get; private set; } = string.Empty;

    [ObservableProperty] public partial IReadOnlyList<KeyValuePair<string, string>> Datos { get; private set; } = [];

    [ObservableProperty] public partial IReadOnlyList<string[]> Kardex { get; private set; } = [];

    [ObservableProperty] public partial IReadOnlyList<string[]> Reservas { get; private set; } = [];

    /// <summary>"Registrar movimiento": Inventario en la pestaña Movimientos con este insumo.</summary>
    [RelayCommand]
    private void RegistrarMovimiento()
    {
        if (PuedeCrear && Item is { } item)
        {
            Navegacion.NavegarA(PageKey.Inventario, new AbrirInventario(PestanaInventario.Movimientos, item.Id));
        }
    }

    [RelayCommand]
    private void VerReservas() => Navegacion.NavegarA(PageKey.Inventario, new AbrirInventario(PestanaInventario.Reservas));

    protected override void Construir(ItemInventario item)
    {
        var u = item.UnidadUso;
        Subtitulo = $"{item.Categoria} · {item.Almacen} · {item.Proveedor}";
        Stock = $"{Num(item.StockPresentaciones)} {item.Presentacion.ToLowerInvariant()}s · {Num(item.StockUso)} {u}";
        Disponible = $"{Num(item.Disponible)} {u}";
        PrecioUso = Moneda(item.FactorConversion > 0 ? (double)item.PrecioPresentacion / item.FactorConversion : 0);
        Valor = Moneda((double)item.Valor);
        ProporcionDisponible = item.StockUso > 0 ? Math.Clamp(item.Disponible / item.StockUso, 0, 1) : 0;
        TextoBarra = $"Disponible {Num(item.Disponible)} · Reservado {Num(item.Reservado)} · Mínimo {Num(item.Minimo)} {u}";
        Datos =
        [
            KeyValuePair.Create("Presentación", $"{item.Presentacion} de {Num(item.CantidadPresentacion)} {item.UnidadPresentacion}"),
            KeyValuePair.Create("Unidad de uso", u),
            KeyValuePair.Create("Factor", $"1 {item.Presentacion.ToLowerInvariant()} = {Num(item.FactorConversion)} {u}"),
            KeyValuePair.Create("Tipo de materia", item.TipoMaterial),
            KeyValuePair.Create("Precio presentación", Moneda((double)item.PrecioPresentacion)),
            KeyValuePair.Create("Stock mínimo", $"{Num(item.Minimo)} {u}"),
        ];
        if (!DatosLocales)
        {
            // Se llenan en CargarAsync con los datos del servidor.
            Kardex = [];
            Reservas = [];
            return;
        }

        Kardex =
        [
            ["08/11/2026", "Entrada", "+ 4 bultos · Compra", "Agroinsumos → Bodega principal"],
            ["05/11/2026", "Salida", "- 2.500 g · Actividad de campo", "Bodega principal → Pancoger"],
            ["02/11/2026", "Ajuste", "+ 500 g · Conteo físico", "Bodega principal"],
        ];
        Reservas =
        [
            ["Fertilización Lote 1", $"1.500 {u}", "12/11/2026", "Activa"],
            ["Control preventivo", $"1.000 {u}", "14/11/2026", "Activa"],
        ];
    }
}

/// <summary>
/// Detalle de herramienta (ToolDetail de Inventario.tsx): depreciación por horas, usos en actividades,
/// mantenimiento y baja, y datos de compra. Los usos son las filas de ejemplo del prototipo.
/// </summary>
public sealed partial class DetalleHerramientaViewModel(
    IInventarioService inventario,
    ISessionService sesion,
    IPermissionService permisos,
    INavigationService navegacion,
    INotificador notificador,
    IOrigenDatos? origenDatos = null)
    : DetalleItemViewModel(PageKey.DetalleHerramienta, inventario, sesion, permisos, navegacion, origenDatos)
{
    protected override bool BuscaInsumo => false;

    [ObservableProperty] public partial string Subtitulo { get; private set; } = string.Empty;

    [ObservableProperty] public partial string TextoHoras { get; private set; } = string.Empty;

    [ObservableProperty] public partial double ProporcionUso { get; private set; }

    [ObservableProperty] public partial IReadOnlyList<KeyValuePair<string, string>> Calculos { get; private set; } = [];

    [ObservableProperty] public partial IReadOnlyList<string[]> Usos { get; private set; } = [];

    [ObservableProperty] public partial IReadOnlyList<KeyValuePair<string, string>> DatosCompra { get; private set; } = [];

    [ObservableProperty] public partial DateTime? FechaMantenimiento { get; set; } = new DateTime(2026, 8, 20);

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TextoBaja))]
    [NotifyCanExecuteChangedFor(nameof(DarDeBajaCommand))]
    public partial DateTime? FechaBaja { get; private set; }

    public string TextoBaja => FechaBaja is null ? "Dar de baja" : "Dada de baja";

    [ObservableProperty] public partial string? MantenimientoGuardado { get; private set; }

    private bool PuedeDarDeBaja() => FechaBaja is null;

    /// <summary>"Dar de baja": registra la fecha de hoy y, si el rol puede editar, deja el ítem en estado "De baja".</summary>
    [RelayCommand(CanExecute = nameof(PuedeDarDeBaja))]
    private async Task DarDeBajaAsync()
    {
        if (Item is not { } item)
        {
            return;
        }

        FechaBaja = DateTime.Today;
        if (!PuedeEditar)
        {
            // El prototipo muestra el botón a todos los roles pero no guarda nada; sin permiso de edición
            // la baja queda solo en pantalla.
            return;
        }

        Item = await Inventario.GuardarItemAsync(item with { Estado = EstadoItem.DeBaja, FechaBaja = DateOnly.FromDateTime(DateTime.Today) });
        notificador.Mostrar($"{item.Nombre} dada de baja");
    }

    /// <summary>
    /// "Guardar mantenimiento". Con datos reales y permiso de edición guarda la fecha en el servidor
    /// (fechaUltimoMantenimiento); en modo simulado, como el prototipo, solo la confirma en pantalla.
    /// </summary>
    [RelayCommand]
    private async Task GuardarMantenimientoAsync()
    {
        if (FechaMantenimiento is not { } fecha)
        {
            return;
        }

        var dia = DateOnly.FromDateTime(fecha);
        if (!DatosLocales && PuedeEditar && Item is { } item)
        {
            Item = await Inventario.GuardarItemAsync(item with { FechaMantenimiento = dia });
        }

        MantenimientoGuardado = $"Mantenimiento guardado: {FormatoCo.Fecha(dia)}";
    }

    protected override void Construir(ItemInventario item)
    {
        var costo = (double)(item.CostoUnitarioAdquisicion ?? item.CostoAdquisicion ?? 0);
        var residual = (double)(item.ValorResidual ?? 0);
        var vida = item.VidaUtilHoras is > 0 and var v ? v : 1;
        var usadas = item.HorasUsadas ?? 0;
        var porHora = (costo - residual) / vida;
        var acumulada = porHora * usadas;
        var libros = Math.Max(residual, costo - acumulada);
        var adquirida = item.FechaAdquisicion is { } f ? FormatoCo.Fecha(f) : "Sin definir";

        Subtitulo = $"{item.Categoria} · {item.Almacen} · Adquirida el {adquirida}";
        TextoHoras = $"{Num(usadas)} de {Num(vida)} · {Num(usadas / vida * 100, 1)} %";
        ProporcionUso = Math.Clamp(usadas / vida, 0, 1);
        Calculos =
        [
            KeyValuePair.Create("Costo de adquisición", Moneda(costo)),
            KeyValuePair.Create("Valor residual", Moneda(residual)),
            KeyValuePair.Create("Depreciación por hora", Moneda(porHora)),
            KeyValuePair.Create("Depreciación acumulada", Moneda(acumulada)),
            KeyValuePair.Create("Valor en libros", Moneda(libros)),
            KeyValuePair.Create("Vida útil", $"{Num(vida)} horas"),
        ];
        if (!DatosLocales)
        {
            // El backend no registra el uso real de cada herramienta por actividad: no se inventan filas.
            Usos = [];
            FechaMantenimiento = item.FechaMantenimiento?.ToDateTime(TimeOnly.MinValue);
            FechaBaja = item.FechaBaja?.ToDateTime(TimeOnly.MinValue) ?? (item.Estado == EstadoItem.DeBaja ? DateTime.Today : null);
        }
        else
        {
            Usos =
            [
                ["02/11/2026", "Limpieza de Lote 1", "5 h", Moneda(porHora * 5), Moneda(libros)],
                ["25/10/2026", "Control de arvenses", "7,5 h", Moneda(porHora * 7.5), Moneda(libros + (porHora * 5))],
                ["18/10/2026", "Mantenimiento de caminos", "4 h", Moneda(porHora * 4), Moneda(libros + (porHora * 12.5))],
            ];
            FechaBaja = item.Estado == EstadoItem.DeBaja ? FechaBaja ?? DateTime.Today : null;
        }

        DatosCompra =
        [
            KeyValuePair.Create("Fecha de adquisición", adquirida),
            KeyValuePair.Create("Proveedor", item.Proveedor),
            KeyValuePair.Create("Categoría", item.Categoria),
            KeyValuePair.Create("Almacén", item.Almacen),
        ];
    }
}
