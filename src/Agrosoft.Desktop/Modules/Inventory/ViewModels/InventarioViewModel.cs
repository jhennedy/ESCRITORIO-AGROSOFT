using Agrosoft.Core.Auth;
using Agrosoft.Core.Common;
using Agrosoft.Core.Finance;
using Agrosoft.Core.Inventory;
using Agrosoft.Core.Security;
using Agrosoft.Core.Users;
using Agrosoft.Desktop.Navigation.Models;
using Agrosoft.Desktop.Navigation.Services;
using Agrosoft.Desktop.Shared;
using Agrosoft.Desktop.Shared.Controls;
using Agrosoft.Desktop.Shared.Services;
using Agrosoft.Desktop.Shared.ViewModels;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Agrosoft.Desktop.Modules.Inventory.ViewModels;

/// <summary>Pestañas de Inventario.</summary>
public enum PestanaInventario
{
    Items,
    Movimientos,
    Reservas,
    Catalogos,
}

/// <summary>Tipo de movimiento de inventario (MovementType).</summary>
public enum TipoMovimiento
{
    Entrada,
    Salida,
    Ajuste,
    Traslado,
}

/// <summary>Parámetro de navegación para abrir Inventario en una pestaña (inventory_open_tab del prototipo).</summary>
public sealed record AbrirInventario(PestanaInventario Pestana, string? ItemId = null, TipoMovimiento Movimiento = TipoMovimiento.Entrada);

/// <summary>
/// Inventario (InventoryHome e ItemsList de Inventario.tsx): encabezado con acciones, pestañas, avisos de stock,
/// indicadores y tabla de insumos y herramientas con búsqueda, filtros por columna y paginación.
/// Crear, editar y eliminar según el módulo Inventario; el valor del inventario solo lo ve el administrador.
/// </summary>
public sealed partial class InventarioViewModel : PageViewModel
{
    /// <summary>Filas por página de la tabla.</summary>
    public const int TamanoPagina = 8;

    private readonly IInventarioService _servicio;
    private readonly INavigationService _navegacion;
    private readonly INotificador _notificador;
    private readonly IDialogService _dialogos;
    private readonly IReservasInventarioService _reservas;
    private readonly IFinanzasService _finanzas;
    private readonly IMovimientosInventarioService? _movimientos;
    private readonly bool _datosLocales;
    private IReadOnlyList<string>? _almacenesServidor;
    private readonly bool _esAprendiz;
    private readonly string _usuario;
    private IReadOnlyList<ItemInventario> _items = [];

    public InventarioViewModel(
        IInventarioService servicio,
        ISessionService sesion,
        IPermissionService permisos,
        INavigationService navegacion,
        INotificador notificador,
        IDialogService dialogos,
        IReservasInventarioService reservas,
        // Solo registra el egreso de demostración del prototipo cuando Inventario es simulado.
        [SoloEnModoSimulado] IFinanzasService finanzas,
        IMovimientosInventarioService? movimientos = null,
        IOrigenDatos? origenDatos = null)
        : base(PageCatalog.Obtener(PageKey.Inventario))
    {
        ArgumentNullException.ThrowIfNull(sesion);
        ArgumentNullException.ThrowIfNull(permisos);
        _servicio = servicio;
        _navegacion = navegacion;
        _notificador = notificador;
        _dialogos = dialogos;
        _reservas = reservas;
        _finanzas = finanzas;
        _movimientos = movimientos;
        _datosLocales = origenDatos?.EsSimulado(typeof(IInventarioService)) ?? true;
        var rol = sesion.SesionActual?.Usuario.Rol;
        _esAprendiz = rol == Rol.Aprendiz;
        _usuario = sesion.SesionActual?.Usuario.NombreCompleto ?? "Administrador";
        PuedeCrear = rol is { } c && permisos.Puede(c, ModuloSistema.Inventario, AccionPermiso.Crear);
        PuedeEditar = rol is { } e && permisos.Puede(e, ModuloSistema.Inventario, AccionPermiso.Editar);
        PuedeEliminar = rol is { } d && permisos.Puede(d, ModuloSistema.Inventario, AccionPermiso.Eliminar);
        // hideInventoryValue: el encargado técnico y el aprendiz no ven el valor del inventario.
        MostrarValor = rol == Rol.Administrador;
        Busqueda = string.Empty;
        FiltroTipo = FiltroCategoria = FiltroAlmacen = FiltroProveedor = FiltroEstado = Todos;
    }

    private const string Todos = "all";

    public bool PuedeCrear { get; }

    public bool PuedeEditar { get; }

    public bool PuedeEliminar { get; }

    public bool MostrarValor { get; }

    public IReadOnlyList<OpcionFiltro> OpcionesTipo { get; } = Opciones("Todos", "Insumo", "Herramienta");

    public IReadOnlyList<OpcionFiltro> OpcionesCategoria { get; private set; } = Opciones("Todas", "Fertilizante", "Agroquímico", "Semillas", "Protección");

    public IReadOnlyList<OpcionFiltro> OpcionesAlmacen { get; private set; } = Opciones("Todas", "Bodega principal", "Cuarto frío", "Taller");

    public IReadOnlyList<OpcionFiltro> OpcionesProveedor { get; private set; } = Opciones("Todos", "Agroinsumos del Huila", "Ferretería La Granja");

    public IReadOnlyList<OpcionFiltro> OpcionesEstado { get; } = Opciones("Todos", "Activo", "Bajo mínimo", "Inactivo");

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TituloPagina), nameof(SubtituloPagina), nameof(MostrarAcciones))]
    public partial PestanaInventario Pestana { get; set; }

    /// <summary>Formulario de la pestaña Movimientos (se recrea al abrirla con otro ítem o tipo).</summary>
    [ObservableProperty]
    public partial MovimientoInventarioViewModel? Movimiento { get; private set; }

    [ObservableProperty]
    public partial ReservasInventarioViewModel? Reservas { get; private set; }

    [ObservableProperty]
    public partial IReadOnlyList<CatalogoViewModel> Catalogos { get; private set; } = [];

    /// <summary>En Reservas el encabezado cambia, como en el prototipo.</summary>
    public string TituloPagina => Pestana == PestanaInventario.Reservas ? "Reservas y herramientas ocupadas" : "Inventario";

    public string SubtituloPagina => Pestana == PestanaInventario.Reservas
        ? "Consulta lo que está apartado para las actividades programadas o en curso. Las reservas se crean al programar una actividad y se liberan al ejecutarla o cancelarla."
        : "Control de insumos, herramientas, stock, movimientos y reservas.";

    /// <summary>"Registrar movimiento" y "Registrar insumo o herramienta": solo en la pestaña de ítems y si el rol puede crear.</summary>
    public bool MostrarAcciones => Pestana == PestanaInventario.Items && PuedeCrear;

    /// <summary>Ítem y tipo con que se abre la pestaña Movimientos.</summary>
    [ObservableProperty]
    public partial string MovimientoItemId { get; private set; } = "in-1";

    [ObservableProperty]
    public partial TipoMovimiento MovimientoTipo { get; private set; }

    [ObservableProperty]
    public partial string Busqueda { get; set; }

    [ObservableProperty]
    public partial string FiltroTipo { get; set; }

    [ObservableProperty]
    public partial string FiltroCategoria { get; set; }

    [ObservableProperty]
    public partial string FiltroAlmacen { get; set; }

    [ObservableProperty]
    public partial string FiltroProveedor { get; set; }

    [ObservableProperty]
    public partial string FiltroEstado { get; set; }

    public string EtiquetaTipo => Etiqueta("Tipo", FiltroTipo, OpcionesTipo);

    public string EtiquetaCategoria => Etiqueta("Categoría", FiltroCategoria, OpcionesCategoria);

    public string EtiquetaAlmacen => Etiqueta("Almacén", FiltroAlmacen, OpcionesAlmacen);

    public string EtiquetaProveedor => Etiqueta("Proveedor", FiltroProveedor, OpcionesProveedor);

    public string EtiquetaEstado => Etiqueta("Estado", FiltroEstado, OpcionesEstado);

    [ObservableProperty]
    public partial IReadOnlyList<AvisoStock> Avisos { get; private set; } = [];

    [ObservableProperty]
    public partial string ValorInventario { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string InsumosBajoMinimo { get; private set; } = "0";

    [ObservableProperty]
    public partial string StockReservado { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string HerramientasYActivos { get; private set; } = "0";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SinResultados))]
    public partial IReadOnlyList<FilaItem> Filas { get; private set; } = [];

    public bool SinResultados => Filas.Count == 0;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(PaginaAnteriorCommand), nameof(PaginaSiguienteCommand))]
    public partial int PaginaTabla { get; private set; }

    [ObservableProperty]
    public partial string TextoPaginacion { get; private set; } = string.Empty;

    private int _totalFiltrado;

    partial void OnBusquedaChanged(string value) => Refiltrar();

    partial void OnFiltroTipoChanged(string value) => Refiltrar();

    partial void OnFiltroCategoriaChanged(string value) => Refiltrar();

    partial void OnFiltroAlmacenChanged(string value) => Refiltrar();

    partial void OnFiltroProveedorChanged(string value) => Refiltrar();

    partial void OnFiltroEstadoChanged(string value) => Refiltrar();

    public override async Task CargarAsync(CancellationToken cancellationToken = default)
    {
        if (Parametro is AbrirInventario abrir)
        {
            MovimientoItemId = abrir.ItemId ?? MovimientoItemId;
            MovimientoTipo = abrir.Movimiento;
            Pestana = abrir.Pestana;
        }

        _items = await _servicio.ObtenerItemsAsync(cancellationToken);
        if (!_datosLocales)
        {
            await CargarFiltrosServidorAsync(cancellationToken);
        }

        Construir();
        CrearMovimiento();

        var (reservasInsumos, reservasHerramientas) = await CargarReservasAsync(cancellationToken);
        Reservas = new ReservasInventarioViewModel(
            reservasInsumos,
            reservasHerramientas,
            mostrarIndicadores: !_esAprendiz,
            actividadId => _navegacion.NavegarA(PageKey.Actividades, actividadId));

        Catalogos =
        [
            new(TipoCatalogo.Categoria, "Categorías", "Clasifican los insumos y las herramientas.",
                await _reservas.ObtenerCatalogoAsync(TipoCatalogo.Categoria, cancellationToken), PuedeEditar, PuedeEliminar, _reservas),
            new(TipoCatalogo.Proveedor, "Proveedores", "A quién se le compran los insumos y las herramientas.",
                await _reservas.ObtenerCatalogoAsync(TipoCatalogo.Proveedor, cancellationToken), PuedeEditar, PuedeEliminar, _reservas),
            new(TipoCatalogo.Almacen, "Almacenes", "Dónde se guardan los productos.",
                await _reservas.ObtenerCatalogoAsync(TipoCatalogo.Almacen, cancellationToken), PuedeEditar, PuedeEliminar, _reservas, ubicacionObligatoria: !_datosLocales),
        ];
    }

    /// <summary>
    /// Las reservas se leen de las actividades (permiso actividades.ver). Si el servidor lo niega, Inventario se carga
    /// igual y la pestaña Reservas queda vacía en lugar de bloquear toda la página.
    /// </summary>
    private async Task<(IReadOnlyList<ReservaInsumo>, IReadOnlyList<ReservaHerramienta>)> CargarReservasAsync(CancellationToken cancellationToken)
    {
        try
        {
            return (await _reservas.ObtenerReservasInsumosAsync(cancellationToken), await _reservas.ObtenerReservasHerramientasAsync(cancellationToken));
        }
        catch (ServicioDatosException ex) when (!_datosLocales && ex.Error.Codigo == ErroresDatos.SinPermiso.Codigo)
        {
            return ([], []);
        }
    }

    private void CrearMovimiento() =>
        Movimiento = new MovimientoInventarioViewModel(
            _items.Where(i => i.EsInsumo).ToList(), MovimientoItemId, MovimientoTipo, PuedeCrear, _finanzas, _notificador, _usuario,
            _movimientos, _datosLocales, _almacenesServidor, _datosLocales ? null : RecargarTrasMovimientoAsync);

    /// <summary>Con datos reales los filtros y los almacenes salen de los catálogos del servidor, no del prototipo.</summary>
    private async Task CargarFiltrosServidorAsync(CancellationToken cancellationToken)
    {
        var categorias = await _reservas.ObtenerCatalogoAsync(TipoCatalogo.Categoria, cancellationToken);
        var proveedores = await _reservas.ObtenerCatalogoAsync(TipoCatalogo.Proveedor, cancellationToken);
        var almacenes = await _reservas.ObtenerCatalogoAsync(TipoCatalogo.Almacen, cancellationToken);
        _almacenesServidor = almacenes.Select(a => a.Nombre).ToList();
        OpcionesCategoria = Opciones("Todas", [.. categorias.Select(c => c.Nombre)]);
        OpcionesProveedor = Opciones("Todos", [.. proveedores.Select(p => p.Nombre)]);
        OpcionesAlmacen = Opciones("Todas", [.. _almacenesServidor]);
        OnPropertyChanged(nameof(OpcionesCategoria));
        OnPropertyChanged(nameof(OpcionesProveedor));
        OnPropertyChanged(nameof(OpcionesAlmacen));
    }

    /// <summary>Tras un movimiento real se vuelve a leer el stock del servidor, conservando la pestaña Movimientos.</summary>
    private async Task RecargarTrasMovimientoAsync()
    {
        var itemId = Movimiento?.ItemId ?? MovimientoItemId;
        _items = await _servicio.ObtenerItemsAsync();
        Construir();
        MovimientoItemId = itemId;
        CrearMovimiento();
    }

    /// <summary>"Registrar movimiento" o "Registrar entrada" de un aviso: abre Movimientos con el ítem y el tipo.</summary>
    [RelayCommand]
    private void RegistrarMovimiento(string? itemId)
    {
        MovimientoItemId = itemId ?? "in-1";
        MovimientoTipo = TipoMovimiento.Entrada;
        CrearMovimiento();
        Pestana = PestanaInventario.Movimientos;
    }

    [RelayCommand]
    private void RegistrarItem()
    {
        if (PuedeCrear)
        {
            _navegacion.NavegarA(PageKey.RegistrarInsumo);
        }
    }

    [RelayCommand]
    private void EditarItem(FilaItem? fila)
    {
        if (PuedeEditar && fila is not null)
        {
            _navegacion.NavegarA(PageKey.RegistrarInsumo, fila.Item.Id);
        }
    }

    /// <summary>Clic en una fila: detalle de insumo o de herramienta.</summary>
    [RelayCommand]
    private void VerDetalle(FilaItem? fila)
    {
        if (fila is not null)
        {
            _navegacion.NavegarA(fila.Item.EsInsumo ? PageKey.DetalleInsumo : PageKey.DetalleHerramienta, fila.Item.Id);
        }
    }

    [RelayCommand]
    private async Task EliminarItemAsync(FilaItem? fila)
    {
        if (!PuedeEliminar || fila is null
            || !await _dialogos.ConfirmarAsync($"¿Eliminar {fila.Item.Nombre}?", "Esta acción no se puede deshacer."))
        {
            return;
        }

        await _servicio.EliminarItemAsync(fila.Item.Id);
        _items = _items.Where(i => i.Id != fila.Item.Id).ToList();
        Construir();
        _notificador.Mostrar($"{fila.Item.Nombre} eliminado");
    }

    [RelayCommand]
    private void LimpiarFiltros()
    {
        FiltroTipo = FiltroCategoria = FiltroAlmacen = FiltroProveedor = FiltroEstado = Todos;
        Busqueda = string.Empty;
    }

    private bool HayPaginaAnterior() => PaginaTabla > 0;

    private bool HayPaginaSiguiente() => (PaginaTabla + 1) * TamanoPagina < _totalFiltrado;

    [RelayCommand(CanExecute = nameof(HayPaginaAnterior))]
    private void PaginaAnterior()
    {
        PaginaTabla = Math.Max(0, PaginaTabla - 1);
        ConstruirFilas();
    }

    [RelayCommand(CanExecute = nameof(HayPaginaSiguiente))]
    private void PaginaSiguiente()
    {
        if (HayPaginaSiguiente())
        {
            PaginaTabla++;
            ConstruirFilas();
        }
    }

    private void Refiltrar()
    {
        PaginaTabla = 0;
        OnPropertyChanged(nameof(EtiquetaTipo));
        OnPropertyChanged(nameof(EtiquetaCategoria));
        OnPropertyChanged(nameof(EtiquetaAlmacen));
        OnPropertyChanged(nameof(EtiquetaProveedor));
        OnPropertyChanged(nameof(EtiquetaEstado));
        ConstruirFilas();
    }

    private void Construir()
    {
        var insumos = _items.Where(i => i.EsInsumo).ToList();
        Avisos = PuedeCrear
            ? insumos.Where(i => i.Disponible <= i.Minimo)
                .Select(i => new AvisoStock(i.Id, i.Disponible <= 0 ? $"{i.Nombre} sin disponible" : $"{i.Nombre} bajo el mínimo"))
                .ToList()
            : [];
        ValorInventario = FormatoCo.Moneda(_items.Sum(i => i.Valor));
        InsumosBajoMinimo = insumos.Count(i => i.Disponible <= i.Minimo).ToString(FormatoCo.Cultura);
        StockReservado = $"{FormatoCo.Numero(insumos.Sum(i => i.Reservado), 0, 0)} unidades de uso";
        HerramientasYActivos = _items.Count(i => !i.EsInsumo).ToString(FormatoCo.Cultura);
        ConstruirFilas();
    }

    private void ConstruirFilas()
    {
        var consulta = Busqueda.Trim();
        var filtrados = _items.Where(i =>
            (consulta.Length == 0 || i.Nombre.Contains(consulta, StringComparison.CurrentCultureIgnoreCase))
            && (FiltroTipo == Todos || FiltroTipo == (i.EsInsumo ? "Insumo" : "Herramienta"))
            && CoincideCategoria(i)
            && (FiltroAlmacen == Todos || FiltroAlmacen == i.Almacen)
            && (FiltroProveedor == Todos || FiltroProveedor == i.Proveedor)
            && (FiltroEstado == Todos || FiltroEstado == i.EstadoMostrado)).ToList();
        _totalFiltrado = filtrados.Count;
        Filas = filtrados.Skip(PaginaTabla * TamanoPagina).Take(TamanoPagina).Select(i => new FilaItem(i)).ToList();
        TextoPaginacion = $"Mostrando {Filas.Count} de {_totalFiltrado}";
        PaginaAnteriorCommand.NotifyCanExecuteChanged();
        PaginaSiguienteCommand.NotifyCanExecuteChanged();
    }

    /// <summary>Las categorías del filtro agrupan las del ítem (matchesCategory del prototipo).</summary>
    private bool CoincideCategoria(ItemInventario item) => FiltroCategoria switch
    {
        Todos => true,
        "Fertilizante" => item.Categoria == "Fertilizantes",
        "Agroquímico" => item.Categoria is "Fungicidas" or "Herbicidas" or "Insecticidas",
        var otra => item.Categoria == otra,
    };

    private static IReadOnlyList<OpcionFiltro> Opciones(string todos, params string[] valores) =>
        [new(Todos, todos), .. valores.Select(v => new OpcionFiltro(v, v))];

    /// <summary>"TIPO" o, con filtro, "TIPO: INSUMO" (SingleSelectFilterHeader).</summary>
    private static string Etiqueta(string nombre, string valor, IReadOnlyList<OpcionFiltro> opciones) =>
        (valor == Todos ? nombre : $"{nombre}: {opciones.FirstOrDefault(o => o.Valor == valor)?.Texto ?? valor}").ToUpperInvariant();
}

/// <summary>Aviso rojo de stock (StockAlert) con su botón "Registrar entrada".</summary>
public sealed record AvisoStock(string ItemId, string Texto);

/// <summary>Fila de la tabla "Insumos y herramientas" con los textos ya formateados.</summary>
public sealed record FilaItem(ItemInventario Item)
{
    public string Nombre => Item.Nombre;

    public EstiloInsignia Tipo => Item.EsInsumo
        ? new("Insumo", "#DCFCE7", "#166534")
        : new("Herramienta", "#E0F2FE", "#0369A1");

    public string Proveedor => string.IsNullOrEmpty(Item.Proveedor) ? "—" : Item.Proveedor;

    /// <summary>"18 bolsas" (insumo) o "1 und" (herramienta).</summary>
    public string Stock => Item.EsInsumo
        ? $"{FormatoCo.Numero(Item.StockPresentaciones, 0, 2)} {TextosInventario.PresentacionPlural(Item.Presentacion)}"
        : $"{FormatoCo.Numero(Item.StockUso, 0, 0)} und";

    /// <summary>"18.000 g" bajo el stock del insumo.</summary>
    public string StockUso => Item.EsInsumo ? $"{FormatoCo.Numero(Item.StockUso, 0, 0)} {Item.UnidadUso}" : string.Empty;

    public string Disponible => Item.EsInsumo ? $"{FormatoCo.Numero(Item.Disponible, 0, 0)} {Item.UnidadUso}" : "—";

    public bool DisponibleAgotado => Item.EsInsumo && Item.Disponible == 0;

    public string Reservado => Item.EsInsumo ? $"Reservado {FormatoCo.Numero(Item.Reservado, 0, 0)} {Item.UnidadUso}" : string.Empty;

    public string Minimo => Item.EsInsumo ? $"{FormatoCo.Numero(Item.Minimo, 0, 0)} {Item.UnidadUso}" : "—";

    public string Valor => FormatoCo.Moneda(Item.Valor);

    public EstiloInsignia Estado => TextosInventario.EstiloEstado(Item.EstadoMostrado);
}

/// <summary>Textos y colores compartidos del módulo Inventario.</summary>
public static class TextosInventario
{
    public static string PresentacionPlural(string presentacion) => presentacion switch
    {
        "Bulto" => "bultos",
        "Botella" => "botellas",
        "Garrafa" => "garrafas",
        "Caja" => "cajas",
        "Bolsa" => "bolsas",
        _ => presentacion.ToLowerInvariant(),
    };

    /// <summary>InventoryStatusBadge: rojo "Bajo mínimo", gris inactivo o de baja, verde el resto.</summary>
    public static EstiloInsignia EstiloEstado(string estado) => estado switch
    {
        "Bajo mínimo" => new(estado, "#FEE2E2", "#B91C1C"),
        "Inactivo" or "De baja" => new(estado, "#F1F5F9", "#64748B"),
        _ => new(estado, "#DCFCE7", "#166534"),
    };
}
