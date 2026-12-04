using System.Collections.ObjectModel;
using Agrosoft.Core.Finance;
using Agrosoft.Core.Inventory;
using Agrosoft.Desktop.Shared;
using Agrosoft.Desktop.Shared.Controls;
using Agrosoft.Desktop.Shared.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Agrosoft.Desktop.Modules.Inventory.ViewModels;

/// <summary>Tarjeta de tipo de movimiento (Entrada, Salida, Ajuste, Traslado).</summary>
public sealed record OpcionMovimiento(TipoMovimiento Tipo, string Titulo, string Texto, string Icono);

/// <summary>
/// Pestaña Movimientos (MovementsScreen de Inventario.tsx): tipo, insumo, cantidades, costo y almacenes.
/// El sistema calcula el costo unitario de uso, el costo total y el valor resultante. Una entrada genera
/// automáticamente el egreso "Compra de insumos" en Finanzas.
/// </summary>
public sealed partial class MovimientoInventarioViewModel : ObservableObject
{
    private readonly IFinanzasService _finanzas;
    private readonly INotificador _notificador;
    private readonly string _usuario;

    private readonly IMovimientosInventarioService? _movimientos;
    private readonly bool _datosLocales;
    private readonly Func<Task>? _alRegistrar;

    /// <param name="movimientos">Servicio de movimientos; con datos reales registra el movimiento y el backend actualiza el stock.</param>
    /// <param name="datosLocales">true en modo simulado: conserva el comportamiento del prototipo (egreso en Finanzas).</param>
    /// <param name="almacenes">Almacenes reales del servidor; si es null se usan los del prototipo.</param>
    /// <param name="alRegistrar">Se invoca tras registrar un movimiento real, para recargar el stock.</param>
    public MovimientoInventarioViewModel(
        IReadOnlyList<ItemInventario> items, string itemId, TipoMovimiento tipo, bool puedeCrear,
        IFinanzasService finanzas, INotificador notificador, string usuario,
        IMovimientosInventarioService? movimientos = null, bool datosLocales = true,
        IReadOnlyList<string>? almacenes = null, Func<Task>? alRegistrar = null)
    {
        _finanzas = finanzas;
        _notificador = notificador;
        _usuario = usuario;
        _movimientos = movimientos;
        _datosLocales = datosLocales;
        _alRegistrar = alRegistrar;
        if (!datosLocales)
        {
            // La API no relaciona movimientos con unidades destino y las actividades aún no están conectadas:
            // no se ofrecen opciones del prototipo que no existen en el servidor.
            Actividades = ["Sin actividad"];
            Almacenes = almacenes is { Count: > 0 } ? almacenes : [];
            AlmacenOrigen = items.FirstOrDefault(i => i.Id == itemId)?.Almacen is { Length: > 0 } a && Almacenes.Contains(a)
                ? a
                : Almacenes.FirstOrDefault() ?? string.Empty;
            AlmacenDestino = Almacenes.FirstOrDefault() ?? string.Empty;
        }

        Items = items.Select(i => new KeyValuePair<string, string>(
            i.Id, $"{i.Nombre} · Disponible {FormatoCo.Numero(i.StockUso - i.Reservado, 0, 0)} {i.UnidadUso}")).ToList();
        _items = items;
        PuedeCrear = puedeCrear;
        Tipo = tipo;
        ItemId = items.Any(i => i.Id == itemId) ? itemId : items.FirstOrDefault()?.Id ?? string.Empty;
    }

    private readonly IReadOnlyList<ItemInventario> _items;

    public static IReadOnlyList<OpcionMovimiento> Opciones { get; } =
    [
        new(TipoMovimiento.Entrada, "Entrada", "Compra o ingreso", "ArrowDownToLine"),
        new(TipoMovimiento.Salida, "Salida", "Consumo o despacho", "ArrowUpFromLine"),
        new(TipoMovimiento.Ajuste, "Ajuste", "Corrección por conteo", "CircleCheck"),
        new(TipoMovimiento.Traslado, "Traslado", "Entre almacenes", "ArrowLeftRight"),
    ];

    public IReadOnlyList<KeyValuePair<string, string>> Items { get; }

    public IReadOnlyList<string> Actividades { get; } = ["Sin actividad", "Fertilización Lote 1", "Control preventivo"];

    public IReadOnlyList<string> Almacenes { get; } = ["Bodega principal", "Cuarto frío", "Taller"];

    public IReadOnlyList<string> Unidades { get; } = ["Pancoger", "Hortalizas", "Frutales"];

    public bool PuedeCrear { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(MostrarOrigen), nameof(MostrarDestino), nameof(MostrarUnidadDestino), nameof(ValorResultante))]
    public partial TipoMovimiento Tipo { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CantidadUso), nameof(CostoUnitarioUso), nameof(ValorResultante))]
    public partial string ItemId { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CantidadUso), nameof(CostoTotal), nameof(ValorResultante))]
    public partial double Presentaciones { get; set; } = 1;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CostoUnitarioUso), nameof(CostoTotal), nameof(ValorResultante))]
    public partial decimal Precio { get; set; } = 50000;

    [ObservableProperty]
    public partial string Actividad { get; set; } = "Sin actividad";

    [ObservableProperty]
    public partial string AlmacenOrigen { get; set; } = "Bodega principal";

    [ObservableProperty]
    public partial string AlmacenDestino { get; set; } = "Bodega principal";

    [ObservableProperty]
    public partial string UnidadDestino { get; set; } = "Pancoger";

    [ObservableProperty]
    public partial string Descripcion { get; set; } = string.Empty;

    public bool MostrarOrigen => Tipo is TipoMovimiento.Salida or TipoMovimiento.Traslado or TipoMovimiento.Ajuste;

    public bool MostrarDestino => Tipo is TipoMovimiento.Entrada or TipoMovimiento.Traslado;

    public bool MostrarUnidadDestino => _datosLocales && Tipo is TipoMovimiento.Salida or TipoMovimiento.Traslado;

    private ItemInventario? Item => _items.FirstOrDefault(i => i.Id == ItemId) ?? _items.FirstOrDefault();

    private decimal Total => (decimal)Presentaciones * Precio;

    public string CantidadUso => Item is { } i ? $"{FormatoCo.Numero(Presentaciones * i.FactorConversion, 0, 0)} {i.UnidadUso}" : "—";

    public string CostoUnitarioUso => Item is { FactorConversion: > 0 } i ? FormatoCo.Moneda(Precio / (decimal)i.FactorConversion) : FormatoCo.Moneda(0);

    public string CostoTotal => FormatoCo.Moneda(Total);

    public string ValorResultante
    {
        get
        {
            if (Item is not { } i)
            {
                return FormatoCo.Moneda(0);
            }

            var actual = (decimal)i.StockPresentaciones * i.PrecioPresentacion;
            return FormatoCo.Moneda(Math.Max(0, actual + (Tipo == TipoMovimiento.Entrada ? Total : -Total)));
        }
    }

    [RelayCommand]
    private void ElegirTipo(TipoMovimiento tipo) => Tipo = tipo;

    /// <summary>"Guardar movimiento": una entrada registra la compra como egreso en Finanzas (appendFinanceTransaction).</summary>
    [RelayCommand]
    private async Task GuardarAsync()
    {
        if (!PuedeCrear || Item is not { } item || Presentaciones <= 0)
        {
            return;
        }

        if (_movimientos is not null)
        {
            await _movimientos.RegistrarAsync(new MovimientoInventario(
                item.Id,
                Tipo switch
                {
                    TipoMovimiento.Salida => TipoMovimientoInventario.Salida,
                    TipoMovimiento.Ajuste => TipoMovimientoInventario.Ajuste,
                    TipoMovimiento.Traslado => TipoMovimientoInventario.Traslado,
                    _ => TipoMovimientoInventario.Entrada,
                },
                Presentaciones,
                Tipo == TipoMovimiento.Entrada ? Precio : null,
                Descripcion,
                MostrarOrigen ? AlmacenOrigen : null,
                MostrarDestino ? AlmacenDestino : null));
        }

        if (!_datosLocales)
        {
            // Con datos reales el backend ya actualizó el stock. Finanzas sigue simulado: no se crea un egreso de demostración.
            _notificador.Mostrar("Movimiento registrado");
            if (_alRegistrar is not null)
            {
                await _alRegistrar();
            }

            return;
        }

        if (Tipo == TipoMovimiento.Entrada)
        {
            var presentacion = item.Presentacion.ToLowerInvariant() + (Presentaciones == 1 ? string.Empty : "s");
            var marca = DateTime.Now.Ticks.ToString(FormatoCo.Cultura);
            await _finanzas.RegistrarTransaccionAsync(new TransaccionFinanciera(
                string.Empty, DateTime.Today.AddHours(12), TipoTransaccion.Egreso, "Compra de insumos",
                $"{item.Nombre} · {FormatoCo.Numero(Presentaciones, 0, 2)} {presentacion}", Total, "compra",
                $"MOV-{marca[^6..]}", _usuario));
        }

        _notificador.Mostrar("Movimiento registrado");
    }
}

/// <summary>Fila de "Insumos reservados".</summary>
public sealed record FilaReservaInsumo(ReservaInsumo Reserva)
{
    public string Nombre => Reserva.Nombre;

    public string Reservado => $"{FormatoCo.Numero(Reserva.Reservado, 0, 0)} {Reserva.Unidad}";

    public string Stock => $"{FormatoCo.Numero(Reserva.Stock, 0, 0)} {Reserva.Unidad}";

    public string Disponible => $"{FormatoCo.Numero(Reserva.Disponible, 0, 0)} {Reserva.Unidad}";

    public bool Agotado => Reserva.Disponible <= 0;

    public string Almacen => Reserva.Almacen;

    public string Actividad => Reserva.Actividad;

    public string Responsable => Reserva.Responsable;

    public string Fecha => FormatoCo.Fecha(Reserva.Fecha);

    public EstiloInsignia Estado => ReservasInventarioViewModel.EstiloReserva(Reserva.Estado);

    public string? ActividadId => Reserva.ActividadId;
}

/// <summary>Fila de "Herramientas ocupadas".</summary>
public sealed record FilaReservaHerramienta(ReservaHerramienta Reserva)
{
    public string Nombre => Reserva.Nombre;

    public string Ocupadas => $"{Reserva.Ocupadas} de {Reserva.Total} ocupadas · ";

    public string Libres => $"{Reserva.Libres} {(Reserva.Libres == 1 ? "libre" : "libres")}";

    public string Almacen => Reserva.Almacen;

    public string Horas => $"{FormatoCo.Numero(Reserva.Horas, 0, 1)} h";

    public string Actividad => Reserva.Actividad;

    public string Responsable => Reserva.Responsable;

    public string Fecha => FormatoCo.Fecha(Reserva.Fecha);

    public EstiloInsignia Estado => ReservasInventarioViewModel.EstiloReserva(Reserva.Estado);

    public string? ActividadId => Reserva.ActividadId;
}

/// <summary>Búsqueda y filtros de una de las dos tablas de reservas.</summary>
public sealed partial class FiltrosReserva : ObservableObject
{
    public const string Todos = "all";

    private readonly Action _alCambiar;

    public FiltrosReserva(Action alCambiar) => _alCambiar = alCambiar;

    [ObservableProperty]
    public partial string Busqueda { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(EtiquetaAlmacen))]
    public partial string Almacen { get; set; } = Todos;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(EtiquetaFecha))]
    public partial string Fecha { get; set; } = Todos;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(EtiquetaEstado))]
    public partial string Estado { get; set; } = Todos;

    public string EtiquetaAlmacen => Etiqueta("Almacén", Almacen, ReservasInventarioViewModel.OpcionesAlmacen);

    public string EtiquetaFecha => Etiqueta("Fecha", Fecha, ReservasInventarioViewModel.OpcionesFecha);

    public string EtiquetaEstado => Etiqueta("Estado", Estado, ReservasInventarioViewModel.OpcionesEstado);

    partial void OnBusquedaChanged(string value) => _alCambiar();

    partial void OnAlmacenChanged(string value) => _alCambiar();

    partial void OnFechaChanged(string value) => _alCambiar();

    partial void OnEstadoChanged(string value) => _alCambiar();

    [RelayCommand]
    private void Limpiar()
    {
        Almacen = Fecha = Estado = Todos;
    }

    public bool Coincide(string nombre, string actividad, string estado, string almacen, DateOnly fecha)
    {
        var consulta = Busqueda.Trim();
        return (consulta.Length == 0 || $"{nombre} {actividad}".Contains(consulta, StringComparison.CurrentCultureIgnoreCase))
            && (Estado == Todos || Estado == estado)
            && (Almacen == Todos || Almacen == almacen)
            && ReservasInventarioViewModel.CoincideFecha(fecha, Fecha);
    }

    private static string Etiqueta(string nombre, string valor, IReadOnlyList<OpcionFiltro> opciones) =>
        (valor == Todos ? nombre : $"{nombre}: {opciones.FirstOrDefault(o => o.Valor == valor)?.Texto ?? valor}").ToUpperInvariant();
}

/// <summary>
/// Pestaña Reservas (ReservationsScreen de Inventario.tsx): aviso de solo consulta, 4 indicadores (no los ve el
/// aprendiz) y las tablas de insumos reservados y herramientas ocupadas con búsqueda y filtros por columna.
/// "Ver actividad" abre el módulo Actividades.
/// </summary>
public sealed partial class ReservasInventarioViewModel : ObservableObject
{
    /// <summary>Fecha de referencia de los filtros de fecha (RESERVATION_REFERENCE_DATE).</summary>
    public static readonly DateOnly FechaReferencia = new(2026, 11, 9);

    private readonly IReadOnlyList<ReservaInsumo> _insumos;
    private readonly IReadOnlyList<ReservaHerramienta> _herramientas;

    public ReservasInventarioViewModel(
        IReadOnlyList<ReservaInsumo> insumos, IReadOnlyList<ReservaHerramienta> herramientas, bool mostrarIndicadores, Action<string?> verActividad)
    {
        _insumos = insumos;
        _herramientas = herramientas;
        MostrarIndicadores = mostrarIndicadores;
        FiltrosInsumos = new FiltrosReserva(Filtrar);
        FiltrosHerramientas = new FiltrosReserva(Filtrar);
        VerActividadCommand = new RelayCommand<string?>(verActividad);
        InsumosReservados = insumos.Count.ToString(FormatoCo.Cultura);
        ValorReservado = FormatoCo.Moneda(insumos.Sum(i => i.ValorReservado));
        HerramientasOcupadas = $"{herramientas.Count} tipos · {herramientas.Sum(h => h.Ocupadas)} und";
        var enUso = insumos.Where(i => i.Estado == "En uso").Select(i => i.Actividad)
            .Concat(herramientas.Where(h => h.Estado == "En uso").Select(h => h.Actividad)).Distinct().Count();
        EnUso = $"{Math.Max(1, enUso)} {(enUso > 1 ? "actividades" : "actividad")}";
        Filtrar();
    }

    public static IReadOnlyList<OpcionFiltro> OpcionesEstado { get; } =
        [new(FiltrosReserva.Todos, "Todos"), new("Reservado", "Reservado"), new("En uso", "En uso")];

    public static IReadOnlyList<OpcionFiltro> OpcionesAlmacen { get; } =
        [new(FiltrosReserva.Todos, "Todos"), new("Bodega principal", "Bodega principal"), new("Cuarto frío", "Cuarto frío"), new("Taller", "Taller")];

    public static IReadOnlyList<OpcionFiltro> OpcionesFecha { get; } =
    [
        new(FiltrosReserva.Todos, "Todas las fechas"),
        new("today", "Hoy"),
        new("week", "Esta semana"),
        new("month", "Este mes"),
        new("next7", "Próximos 7 días"),
    ];

    public bool MostrarIndicadores { get; }

    public string InsumosReservados { get; }

    public string ValorReservado { get; }

    public string HerramientasOcupadas { get; }

    public string EnUso { get; }

    public FiltrosReserva FiltrosInsumos { get; }

    public FiltrosReserva FiltrosHerramientas { get; }

    public IRelayCommand<string?> VerActividadCommand { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SinInsumos))]
    public partial IReadOnlyList<FilaReservaInsumo> Insumos { get; private set; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SinHerramientas))]
    public partial IReadOnlyList<FilaReservaHerramienta> Herramientas { get; private set; } = [];

    public bool SinInsumos => Insumos.Count == 0;

    public bool SinHerramientas => Herramientas.Count == 0;

    /// <summary>ReservationBadge: azul "En uso", verde "Reservado".</summary>
    public static EstiloInsignia EstiloReserva(string estado) => estado == "En uso"
        ? new(estado, "#DBEAFE", "#1D4ED8")
        : new(estado, "#DCFCE7", "#166534");

    /// <summary>matchesReservationDate del prototipo.</summary>
    public static bool CoincideFecha(DateOnly fecha, string filtro)
    {
        var referencia = FechaReferencia;
        switch (filtro)
        {
            case FiltrosReserva.Todos:
                return true;
            case "today":
                return fecha == referencia;
            case "month":
                return fecha.Year == referencia.Year && fecha.Month == referencia.Month;
            case "week":
                var dia = (int)referencia.DayOfWeek == 0 ? 7 : (int)referencia.DayOfWeek;
                var inicio = referencia.AddDays(1 - dia);
                return fecha >= inicio && fecha <= inicio.AddDays(6);
            default:
                return fecha >= referencia && fecha <= referencia.AddDays(7);
        }
    }

    private void Filtrar()
    {
        if (FiltrosInsumos is null || FiltrosHerramientas is null)
        {
            return;
        }

        Insumos = _insumos.Where(r => FiltrosInsumos.Coincide(r.Nombre, r.Actividad, r.Estado, r.Almacen, r.Fecha))
            .Select(r => new FilaReservaInsumo(r)).ToList();
        Herramientas = _herramientas.Where(r => FiltrosHerramientas.Coincide(r.Nombre, r.Actividad, r.Estado, r.Almacen, r.Fecha))
            .Select(r => new FilaReservaHerramienta(r)).ToList();
    }
}

/// <summary>Fila de un catálogo con su índice para editar o eliminar.</summary>
public sealed record FilaCatalogo(int Indice, EntradaCatalogo Entrada, bool EsCategoria)
{
    public string Nombre => Entrada.Nombre;

    public string Detalle => Entrada.Detalle;

    public string Descripcion => Entrada.Descripcion;

    /// <summary>CatalogTypeBadge: azul "Herramienta", verde "Insumo".</summary>
    public EstiloInsignia Tipo => Entrada.Detalle == "Herramienta"
        ? new("Herramienta", "#E0F2FE", "#0369A1")
        : new(Entrada.Detalle, "#DCFCE7", "#166534");
}

/// <summary>
/// Un catálogo (CatalogManager de Inventario.tsx): tabla y formulario "Agregar" / "Editar" con su botón
/// deshabilitado mientras el nombre está vacío.
/// </summary>
public sealed partial class CatalogoViewModel : ObservableObject
{
    private readonly IReservasInventarioService _servicio;
    private readonly List<EntradaCatalogo> _entradas;
    private readonly bool _ubicacionObligatoria;

    public CatalogoViewModel(
        TipoCatalogo tipo, string titulo, string subtitulo, IReadOnlyList<EntradaCatalogo> entradas,
        bool puedeEditar, bool puedeEliminar, IReservasInventarioService servicio, bool ubicacionObligatoria = false)
    {
        _ubicacionObligatoria = ubicacionObligatoria;
        Clase = tipo;
        Titulo = titulo;
        Subtitulo = subtitulo;
        PuedeEditar = puedeEditar;
        PuedeEliminar = puedeEliminar;
        _servicio = servicio;
        _entradas = entradas.ToList();
        Construir();
    }

    public TipoCatalogo Clase { get; }

    public string Titulo { get; }

    public string Subtitulo { get; }

    public bool PuedeEditar { get; }

    public bool PuedeEliminar { get; }

    public bool EsCategoria => Clase == TipoCatalogo.Categoria;

    public bool EsAlmacen => Clase == TipoCatalogo.Almacen;

    public bool TieneDescripcion => Clase != TipoCatalogo.Proveedor;

    public IReadOnlyList<string> Tipos { get; } = ["Insumo", "Herramienta"];

    public ObservableCollection<FilaCatalogo> Filas { get; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TituloFormulario), nameof(TextoBoton))]
    public partial int? Editando { get; private set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(GuardarCommand))]
    public partial string Nombre { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string TipoCategoria { get; set; } = "Insumo";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(GuardarCommand))]
    public partial string Ubicacion { get; set; } = string.Empty;

    /// <summary>La API exige la ubicación del almacén; en modo simulado es opcional como en el prototipo.</summary>
    public bool UbicacionObligatoria => EsAlmacen && _ubicacionObligatoria;

    [ObservableProperty]
    public partial string Descripcion { get; set; } = string.Empty;

    public string TituloFormulario => Editando is null ? "Agregar" : "Editar";

    public string TextoBoton => Editando is null ? "Agregar" : "Guardar cambios";

    private bool PuedeGuardar() => !string.IsNullOrWhiteSpace(Nombre) && (!UbicacionObligatoria || !string.IsNullOrWhiteSpace(Ubicacion));

    [RelayCommand(CanExecute = nameof(PuedeGuardar))]
    private async Task GuardarAsync()
    {
        var detalle = Clase switch
        {
            TipoCatalogo.Categoria => TipoCategoria,
            TipoCatalogo.Almacen => Ubicacion.Trim(),
            _ => string.Empty,
        };
        var entrada = new EntradaCatalogo(Nombre.Trim(), detalle, TieneDescripcion ? Descripcion.Trim() : string.Empty);
        var anteriores = _entradas.ToList();
        if (Editando is { } indice && indice < _entradas.Count)
        {
            // Se conserva el identificador del servidor para que la edición sea una actualización y no un alta.
            _entradas[indice] = entrada with { Id = _entradas[indice].Id };
        }
        else
        {
            _entradas.Add(entrada);
        }

        Limpiar();
        await GuardarCambiosAsync(anteriores);
    }

    [RelayCommand]
    private void Editar(FilaCatalogo? fila)
    {
        if (fila is null || !PuedeEditar)
        {
            return;
        }

        Editando = fila.Indice;
        Nombre = fila.Nombre;
        TipoCategoria = EsCategoria && !string.IsNullOrEmpty(fila.Detalle) ? fila.Detalle : "Insumo";
        Ubicacion = EsAlmacen ? fila.Detalle : string.Empty;
        Descripcion = fila.Descripcion;
    }

    [RelayCommand]
    private async Task EliminarAsync(FilaCatalogo? fila)
    {
        if (fila is null || !PuedeEliminar || fila.Indice >= _entradas.Count)
        {
            return;
        }

        var anteriores = _entradas.ToList();
        _entradas.RemoveAt(fila.Indice);
        if (Editando == fila.Indice)
        {
            Limpiar();
        }

        await GuardarCambiosAsync(anteriores);
    }

    private void Limpiar()
    {
        Nombre = Ubicacion = Descripcion = string.Empty;
        TipoCategoria = "Insumo";
        Editando = null;
    }

    /// <summary>
    /// Guarda la lista y la reemplaza por la que devuelve el servicio (con los identificadores del servidor). Si el
    /// servidor rechaza el cambio, se restaura la lista anterior y el error sube al manejador global, que lo muestra.
    /// </summary>
    private async Task GuardarCambiosAsync(List<EntradaCatalogo> anteriores)
    {
        Construir();
        try
        {
            var guardadas = await _servicio.GuardarCatalogoAsync(Clase, _entradas.ToList());
            _entradas.Clear();
            _entradas.AddRange(guardadas);
        }
        catch
        {
            _entradas.Clear();
            _entradas.AddRange(anteriores);
            throw;
        }
        finally
        {
            Construir();
        }
    }

    private void Construir()
    {
        Filas.Clear();
        for (var i = 0; i < _entradas.Count; i++)
        {
            Filas.Add(new FilaCatalogo(i, _entradas[i], EsCategoria));
        }
    }
}
