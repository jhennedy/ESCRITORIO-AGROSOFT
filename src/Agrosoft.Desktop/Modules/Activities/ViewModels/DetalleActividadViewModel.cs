using System.Collections.ObjectModel;
using System.IO;
using Agrosoft.Core.Activities;
using Agrosoft.Core.Finance;
using Agrosoft.Core.Inventory;
using Agrosoft.Desktop.Shared.Controls;
using Agrosoft.Desktop.Shared.Services;
using Agrosoft.Desktop.Shared.ViewModels;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Agrosoft.Desktop.Modules.Activities.ViewModels;

/// <summary>Pestañas del detalle (ActivityDetailTab).</summary>
public enum PestanaActividad
{
    Resumen,
    Insumos,
    Herramientas,
    Evidencias,
    Historial,
}

/// <summary>Insumo de la actividad con el uso real y el costo unitario editables en la tabla "Registrar uso real".</summary>
public sealed partial class FilaInsumoActividad : ObservableObject
{
    private readonly Action _alEditar;

    public FilaInsumoActividad(InsumoActividad insumo, Action alEditar)
    {
        Nombre = insumo.Nombre;
        Reservado = insumo.Reservado;
        Unidad = insumo.Unidad;
        Almacen = insumo.Almacen;
        DisponibleDespues = insumo.DisponibleDespues;
        _usado = Texto(insumo.Usado);
        _costoUnitario = Texto((double)insumo.CostoUnitario);
        _alEditar = alEditar;
    }

    public string Nombre { get; }

    public double Reservado { get; }

    public string Unidad { get; }

    public string Almacen { get; }

    public double DisponibleDespues { get; }

    public string ReservadoTexto => $"{TextosActividades.Numero(Reservado)} {Unidad}";

    public string DisponibleTexto => $"{TextosActividades.Numero(DisponibleDespues)} {Unidad}";

    private string _usado;
    private string _costoUnitario;

    public string Usado
    {
        get => _usado;
        set
        {
            if (SetProperty(ref _usado, value))
            {
                OnPropertyChanged(nameof(CostoTotalTexto));
                _alEditar();
            }
        }
    }

    public string CostoUnitario
    {
        get => _costoUnitario;
        set
        {
            if (SetProperty(ref _costoUnitario, value))
            {
                OnPropertyChanged(nameof(CostoTotalTexto));
                _alEditar();
            }
        }
    }

    public double UsadoValor => TextosActividades.LeerNumero(Usado);

    public decimal CostoUnitarioValor => (decimal)TextosActividades.LeerNumero(CostoUnitario);

    public decimal CostoTotal => (decimal)UsadoValor * CostoUnitarioValor;

    public string CostoTotalTexto => TextosActividades.Dinero(CostoTotal);

    /// <summary>Asigna uso real y costo sin marcar la tabla como editada (lo hace quien llama).</summary>
    public void Asignar(double usado, decimal costo)
    {
        _usado = Texto(usado);
        _costoUnitario = Texto((double)costo);
        OnPropertyChanged(nameof(Usado));
        OnPropertyChanged(nameof(CostoUnitario));
        OnPropertyChanged(nameof(CostoTotalTexto));
    }

    public InsumoActividad AModelo() => new(Nombre, Reservado, UsadoValor, Unidad, CostoUnitarioValor, Almacen, DisponibleDespues);

    /// <summary>Valor editable sin separador de miles (input type="number" del prototipo).</summary>
    private static string Texto(double valor) => valor.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
}

/// <summary>Responsable asignado (tarjeta con iniciales).</summary>
public sealed record FilaAsignado(ResponsableActividad Responsable)
{
    public string Iniciales => string.Concat(Responsable.Nombre.Split(' ', StringSplitOptions.RemoveEmptyEntries).Take(2).Select(p => p[0]));

    public string Nombre => Responsable.Nombre;

    public string Detalle => $"{Responsable.Rol} · {TextosActividades.Numero(Responsable.Horas)} h";

    public string Costo => TextosActividades.Dinero(Responsable.Costo);
}

/// <summary>Herramienta asignada.</summary>
public sealed record FilaHerramientaActividad(HerramientaActividad Herramienta, EstiloInsignia Estado)
{
    public string Nombre => Herramienta.Nombre;

    public string Tipo => Herramienta.Tipo;

    public string Unidades => $"{Herramienta.Unidades} und";

    public string Horas => $"{TextosActividades.Numero(Herramienta.Horas)} h";

    public string Almacen => Herramienta.Almacen;
}

/// <summary>Servicio contratado.</summary>
public sealed record FilaServicio(ServicioActividad Servicio)
{
    public string Nombre => Servicio.Nombre;

    public string Proveedor => Servicio.Proveedor;

    public string Horas => $"{TextosActividades.Numero(Servicio.Horas)} h";

    public string Precio => TextosActividades.Dinero(Servicio.PrecioHora);

    public string Costo => TextosActividades.Dinero(Servicio.Costo);
}

/// <summary>Evidencia fotográfica (marcador con leyenda) o fotografía cargada.</summary>
public sealed record FilaEvidencia(string Leyenda, bool Cargada);

/// <summary>Entrada del historial de la actividad.</summary>
public sealed record EntradaHistorial(string Titulo, string Detalle, string Motivo, string Pie, bool Actual);

/// <summary>Fila de costos desglosados.</summary>
public sealed record FilaCosto(string Rotulo, string Valor, bool Total);

/// <summary>
/// Detalle de actividad (ActivityDetailScreen): pestañas Resumen, Insumos, Herramientas y servicios, Evidencias e Historial.
/// "Editar" (quien puede editar), "Cambiar estado" (quien puede aprobar: administrador), reservas, uso real, servicios y
/// fotografías. Al completar la actividad se registra el egreso en Finanzas y se liberan sus reservas de Inventario.
/// </summary>
public sealed partial class DetalleActividadViewModel : ViewModelBase
{
    private readonly IActividadesService _servicio;
    private readonly IReservasInventarioService _reservas;
    private readonly IFinanzasService _finanzas;
    private readonly IDialogService _dialogos;
    private readonly INotificador _notificador;
    private readonly ISelectorArchivos _selector;
    private readonly string _usuario;
    private readonly bool _datosReales;
    private DetalleActividad _detalle = DetalleActividad.Vacio(string.Empty);

    public DetalleActividadViewModel(
        Actividad actividad, IActividadesService servicio, IReservasInventarioService reservas, IFinanzasService finanzas, IDialogService dialogos,
        INotificador notificador, ISelectorArchivos selector, string usuario, bool puedeEditar, bool puedeAprobar, bool datosReales = false)
    {
        _datosReales = datosReales;
        Actividad = actividad;
        _servicio = servicio;
        _reservas = reservas;
        _finanzas = finanzas;
        _dialogos = dialogos;
        _notificador = notificador;
        _selector = selector;
        _usuario = usuario;
        PuedeEditar = puedeEditar;
        PuedeAprobar = puedeAprobar;
    }

    public bool PuedeEditar { get; }

    public bool PuedeAprobar { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Estado), nameof(Subtitulo), nameof(TituloPagina), nameof(EstadoReservas), nameof(TituloUltimoCambio), nameof(Hechos),
        nameof(DescripcionTexto), nameof(Historial), nameof(NotaCosto), nameof(Costos), nameof(PieUltimoCambio))]
    public partial Actividad Actividad { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TituloPagina), nameof(EnResumen), nameof(EnInsumos), nameof(EnHerramientas), nameof(EnEvidencias), nameof(EnHistorial))]
    public partial PestanaActividad Pestana { get; set; }

    public bool EnResumen => Pestana == PestanaActividad.Resumen;

    public bool EnInsumos => Pestana == PestanaActividad.Insumos;

    public bool EnHerramientas => Pestana == PestanaActividad.Herramientas;

    public bool EnEvidencias => Pestana == PestanaActividad.Evidencias;

    public bool EnHistorial => Pestana == PestanaActividad.Historial;

    public string TituloPagina => Pestana switch
    {
        PestanaActividad.Resumen => Actividad.Nombre,
        PestanaActividad.Insumos => $"Insumos · {Actividad.Nombre}",
        PestanaActividad.Herramientas => $"Herramientas y servicios · {Actividad.Nombre}",
        PestanaActividad.Evidencias => $"Evidencias · {Actividad.Nombre}",
        _ => $"Historial · {Actividad.Nombre}",
    };

    public EstiloInsignia Estado => TextosActividades.Estado(Actividad.Estado);

    public string Subtitulo => $"{Actividad.Tipo} · {Actividad.Subtipo} · {Actividad.Unidad} · {Actividad.Lote}";

    public string DescripcionTexto => Actividad.Descripcion;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Hechos), nameof(Historial))]
    public partial double Horas { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Historial))]
    public partial decimal Tarifa { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PieUltimoCambio), nameof(Historial))]
    public partial string Motivo { get; private set; } = string.Empty;

    public IReadOnlyList<KeyValuePair<string, string>> Hechos =>
    [
        new("Fecha y hora", $"{TextosActividades.Fecha(Actividad.Fecha)} · {TextosActividades.Hora(Actividad.Hora)}"),
        new("Tipo - subtipo", $"{Actividad.Tipo} · {Actividad.Subtipo}"),
        new("Ubicación", $"{Actividad.Unidad} · {Actividad.Lote}"),
        new("Cultivo", Actividad.Cultivo),
        new("Responsable principal", Actividad.Responsable),
        new("Estado", Estado.Texto),
        new("Horas de actividad", $"{TextosActividades.Numero(Horas)} horas"),
        new("Cantidad de plantas", $"{TextosActividades.Numero(_detalle.Plantas)} plantas"),
    ];

    public ObservableCollection<FilaInsumoActividad> Insumos { get; } = [];

    public ObservableCollection<HerramientaActividad> HerramientasModelo { get; } = [];

    [ObservableProperty]
    public partial IReadOnlyList<FilaHerramientaActividad> Herramientas { get; private set; } = [];

    public ObservableCollection<FilaServicio> Servicios { get; } = [];

    public ObservableCollection<FilaEvidencia> Evidencias { get; } = [];

    [ObservableProperty]
    public partial IReadOnlyList<FilaAsignado> Asignados { get; private set; } = [];

    public IReadOnlyList<FilaCosto> Costos =>
    [
        new("Mano de obra", TextosActividades.Dinero(_detalle.Costos.ManoObra), false),
        new("Insumos", TextosActividades.Dinero(_detalle.Costos.Insumos), false),
        new("Servicios", TextosActividades.Dinero(_detalle.Costos.Servicios), false),
        new("Depreciación", TextosActividades.Dinero(_detalle.Costos.Depreciacion), false),
        new("Costo total", TextosActividades.Dinero(Actividad.Costo), true),
    ];

    public string NotaCosto => $"Este costo se acumula en el valor total del cultivo {Actividad.Cultivo} ubicado en {Actividad.Lote}.";

    [ObservableProperty]
    public partial string ResumenInsumos { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string ResumenHerramientas { get; private set; } = string.Empty;

    public string EstadoReservas => Actividad.Estado switch
    {
        EstadoActividad.EnProgreso => "En uso",
        EstadoActividad.Completada => "Liberadas",
        _ => "Reservadas",
    };

    public EstiloInsignia EstadoReservaInsumo => Actividad.Estado == EstadoActividad.Completada
        ? new("Liberada", "#E0F2FE", "#0369A1") : new("Reservada", "#E0F2FE", "#0369A1");

    public string TituloUltimoCambio => _detalle.Historial is { } real
        ? real.FirstOrDefault()?.Titulo ?? "Sin cambios registrados"
        : Actividad.Estado == EstadoActividad.Completada ? "Actividad marcada como completada" : "Actividad actualizada";

    public string PieUltimoCambio => _detalle.Historial is { } real
        ? real.FirstOrDefault() is { } ultimo ? Pie(ultimo, " a las ") : string.Empty
        : $"Laura Gómez · {TextosActividades.Fecha(Actividad.Fecha)} a las {TextosActividades.Hora(Actividad.Hora)}";

    /// <summary>«Usuario · 09 ago 2026 · 07:00» (sin usuario cuando el backend no lo informa).</summary>
    private static string Pie(CambioActividad cambio, string separadorHora)
    {
        var fecha = $"{TextosActividades.Fecha(DateOnly.FromDateTime(cambio.Fecha))}{separadorHora}{TextosActividades.Hora(TimeOnly.FromDateTime(cambio.Fecha))}";
        return string.IsNullOrEmpty(cambio.Usuario) ? fecha : $"{cambio.Usuario} · {fecha}";
    }

    [ObservableProperty]
    public partial string TotalInsumos { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string EvidenciaAntes { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string EvidenciaDespues { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial bool ReservasEditadas { get; private set; }

    [ObservableProperty]
    public partial bool UsoEditado { get; private set; }

    [ObservableProperty]
    public partial bool HerramientasEditadas { get; private set; }

    [ObservableProperty]
    public partial bool ServiciosEditados { get; private set; }

    public bool MostrarGuardarReservas => PuedeEditar && ReservasEditadas;

    public bool MostrarGuardarUso => PuedeEditar && UsoEditado;

    partial void OnReservasEditadasChanged(bool value) => OnPropertyChanged(nameof(MostrarGuardarReservas));

    partial void OnUsoEditadoChanged(bool value) => OnPropertyChanged(nameof(MostrarGuardarUso));

    public IReadOnlyList<EntradaHistorial> Historial
    {
        get
        {
            if (_detalle.Historial is { } real)
            {
                return real.Select((c, i) => new EntradaHistorial(c.Titulo, c.Descripcion, c.Motivo, Pie(c, " · "), i == 0)).ToList();
            }

            var fecha = TextosActividades.Fecha(Actividad.Fecha);
            var estado = Estado.Texto;
            return
            [
                new($"Estado cambiado a {estado}", $"El estado pasó a {estado.ToLowerInvariant()} después de verificar la ejecución de {Actividad.Nombre.ToLowerInvariant()}.",
                    Motivo, $"Laura Gómez · {fecha} · {TextosActividades.Hora(Actividad.Hora)}", true),
                new("Horas y tarifa de mano de obra modificadas", $"Las horas quedaron en {TextosActividades.Numero(Horas)} y la tarifa en {TextosActividades.Dinero(Tarifa)} por hora.",
                    "Ajuste según el registro real de la jornada", $"{Actividad.Responsable} · {fecha} · 10:25", false),
                new("Costos e insumos actualizados", $"Se actualizaron {Actividad.Insumos.Count} insumos usados en la actividad.",
                    "Registro de consumo real", $"{Actividad.Responsable} · {fecha} · 09:50", false),
                new("Actividad programada", $"Se creó la actividad en {Actividad.Lote} y se asignó a {Actividad.Responsable}.",
                    "Programación inicial", "Administrador · 05 ago 2026 · 16:40", false),
            ];
        }
    }

    public async Task CargarAsync()
    {
        _detalle = await _servicio.ObtenerDetalleAsync(Actividad.Id);
        Horas = _detalle.Horas;
        Tarifa = _detalle.TarifaHora;
        Motivo = _detalle.MotivoCambio;
        EvidenciaAntes = _detalle.EvidenciaAntes;
        EvidenciaDespues = _detalle.EvidenciaDespues;
        Asignados = _detalle.Responsables.Select(r => new FilaAsignado(r)).ToList();
        Insumos.Clear();
        foreach (var insumo in _detalle.Insumos)
        {
            Insumos.Add(new FilaInsumoActividad(insumo, AlEditarUso));
        }

        HerramientasModelo.Clear();
        foreach (var herramienta in _detalle.Herramientas)
        {
            HerramientasModelo.Add(herramienta);
        }

        Servicios.Clear();
        foreach (var servicio in _detalle.Servicios)
        {
            Servicios.Add(new FilaServicio(servicio));
        }

        Evidencias.Clear();
        Evidencias.Add(new FilaEvidencia(EvidenciaAntes, false));
        Evidencias.Add(new FilaEvidencia(EvidenciaDespues, false));
        foreach (var nombre in _detalle.EvidenciasCargadas)
        {
            Evidencias.Add(new FilaEvidencia(nombre, true));
        }

        ActualizarResumen();
        OnPropertyChanged(string.Empty);
    }

    /// <summary>Volver desde una pestaña lleva al resumen; desde el resumen, el detalle se cierra.</summary>
    public bool VolverAResumen()
    {
        if (Pestana == PestanaActividad.Resumen)
        {
            return false;
        }

        Pestana = PestanaActividad.Resumen;
        return true;
    }

    [RelayCommand]
    private void IrA(PestanaActividad pestana) => Pestana = pestana;

    [RelayCommand]
    private void Editar()
    {
        if (PuedeEditar)
        {
            _dialogos.Abrir(new EditarActividadViewModel(Actividad, Horas, Tarifa, GuardarEdicionAsync));
        }
    }

    [RelayCommand]
    private void CambiarEstado()
    {
        if (PuedeAprobar)
        {
            _dialogos.Abrir(new CambiarEstadoActividadViewModel(Actividad.Estado, GuardarEstadoAsync));
        }
    }

    [RelayCommand]
    private async Task AgregarReservaInsumoAsync()
    {
        if (PuedeEditar)
        {
            var opciones = await _servicio.ObtenerInsumosReservablesAsync();
            _dialogos.Abrir(new NuevaReservaViewModel(Actividad, opciones.Select(i => new OpcionReserva(i.ItemId, i.Nombre, i.Unidad, i.Disponible)).ToList(), AgregarInsumoReservado));
        }
    }

    [RelayCommand]
    private void AgregarUsoReal()
    {
        if (PuedeEditar)
        {
            _dialogos.Abrir(new UsoRealViewModel(Insumos.Select(i => i.Nombre).Distinct().ToList(), RegistrarUso));
        }
    }

    [RelayCommand]
    private async Task AgregarReservaHerramientaAsync()
    {
        if (PuedeEditar)
        {
            var opciones = await _servicio.ObtenerHerramientasReservablesAsync();
            _dialogos.Abrir(new NuevaReservaViewModel(Actividad, opciones.Select(h => new OpcionReserva(h.ItemId, h.Nombre, "und", h.Disponible)).ToList(), AgregarHerramientaReservada));
        }
    }

    [RelayCommand]
    private void AgregarServicio()
    {
        if (PuedeEditar)
        {
            _dialogos.Abrir(new ServicioActividadViewModel(s =>
            {
                Servicios.Add(new FilaServicio(s));
                ServiciosEditados = true;
            }));
        }
    }

    [RelayCommand]
    private async Task GuardarReservasAsync()
    {
        await PersistirAsync(conReservas: true);
        ReservasEditadas = false;
        _notificador.Mostrar("Reservas de insumos guardadas");
    }

    [RelayCommand]
    private async Task GuardarUsoAsync()
    {
        await PersistirAsync(conReservas: false);
        UsoEditado = false;
        _notificador.Mostrar("Uso real de insumos guardado");
    }

    [RelayCommand]
    private async Task GuardarHerramientasAsync()
    {
        await PersistirAsync(conReservas: true);
        HerramientasEditadas = false;
        _notificador.Mostrar("Reservas de herramientas guardadas");
    }

    [RelayCommand]
    private async Task GuardarServiciosAsync()
    {
        await PersistirAsync(conReservas: false);
        ServiciosEditados = false;
        await RecargarRealAsync();
        _notificador.Mostrar("Servicios y maquinaria actualizados");
    }

    [RelayCommand]
    private async Task CargarFotografiasAsync()
    {
        if (!PuedeEditar || _selector.SeleccionarImagen() is not { } ruta)
        {
            return;
        }

        await _servicio.AgregarEvidenciaAsync(Actividad.Id, ruta);
        Evidencias.Add(new FilaEvidencia(Path.GetFileName(ruta), true));
        await PersistirAsync(conReservas: false);
    }

    private void AlEditarUso()
    {
        UsoEditado = true;
        ActualizarResumen();
    }

    private void AgregarInsumoReservado(OpcionReserva opcion, double cantidad)
    {
        var reservable = opcion;
        Insumos.Add(new FilaInsumoActividad(
            new InsumoActividad(reservable.Nombre, cantidad, 0, reservable.Unidad, 0, "Bodega principal", reservable.Disponible - cantidad), AlEditarUso));
        _ = CompletarInsumoAsync(opcion.ItemId);
        ReservasEditadas = true;
        ActualizarResumen();
    }

    /// <summary>Completa almacén y costo unitario del insumo recién reservado con los datos del inventario.</summary>
    private async Task CompletarInsumoAsync(string itemId)
    {
        var item = (await _servicio.ObtenerInsumosReservablesAsync()).FirstOrDefault(i => i.ItemId == itemId);
        if (item is null || Insumos.LastOrDefault() is not { } fila || fila.Nombre != item.Nombre)
        {
            return;
        }

        var indice = Insumos.Count - 1;
        Insumos[indice] = new FilaInsumoActividad(
            new InsumoActividad(item.Nombre, fila.Reservado, 0, item.Unidad, item.CostoUnitario, item.Almacen, fila.DisponibleDespues), AlEditarUso);
    }

    private void AgregarHerramientaReservada(OpcionReserva opcion, double cantidad)
    {
        _ = AgregarHerramientaAsync(opcion.ItemId, (int)cantidad);
    }

    private async Task AgregarHerramientaAsync(string itemId, int unidades)
    {
        var item = (await _servicio.ObtenerHerramientasReservablesAsync()).First(h => h.ItemId == itemId);
        HerramientasModelo.Add(new HerramientaActividad(item.Nombre, item.Tipo, 0, 0, unidades, item.Almacen));
        HerramientasEditadas = true;
        ActualizarResumen();
    }

    private void RegistrarUso(string nombre, double usado, decimal costo)
    {
        foreach (var fila in Insumos.Where(i => i.Nombre == nombre))
        {
            fila.Asignar(usado, costo);
        }

        UsoEditado = true;
        ActualizarResumen();
    }

    private async Task GuardarEdicionAsync(double horas, decimal tarifa, string descripcion)
    {
        Horas = horas;
        Tarifa = tarifa;
        Actividad = Actividad with { Descripcion = string.IsNullOrWhiteSpace(descripcion) ? Actividad.Descripcion : descripcion.Trim() };
        await _servicio.GuardarActividadAsync(Actividad);
        await PersistirAsync(conReservas: false);
        await RecargarRealAsync();
        _notificador.Mostrar("Actividad actualizada correctamente");
    }

    private async Task GuardarEstadoAsync(EstadoActividad estado, string motivo)
    {
        await _servicio.CambiarEstadoAsync(Actividad.Id, estado, motivo);
        Actividad = Actividad with { Estado = estado };
        if (!string.IsNullOrWhiteSpace(motivo))
        {
            Motivo = motivo.Trim();
        }

        if (estado == EstadoActividad.Completada)
        {
            // Con datos reales el backend ya suma el costo al cultivo; Finanzas aún es simulado y no se mezcla.
            if (!_datosReales)
            {
                await RegistrarEgresoAsync();
            }

            await _reservas.LiberarActividadAsync(Actividad.Id);
        }
        else
        {
            await _reservas.CambiarEstadoActividadAsync(Actividad.Id, estado == EstadoActividad.EnProgreso ? "En uso" : "Reservado");
        }

        ActualizarResumen();
        await RecargarRealAsync();
        _notificador.Mostrar("Estado actualizado y registrado en el historial");
    }

    /// <summary>appendFinanceTransaction: el costo de la actividad completada se registra una sola vez como egreso.</summary>
    private async Task RegistrarEgresoAsync()
    {
        var id = $"activity-{Actividad.Id}";
        if ((await _finanzas.ObtenerTransaccionesAsync()).Any(t => t.Id == id))
        {
            return;
        }

        var categoria = Actividad.Subtipo.Contains("control", StringComparison.OrdinalIgnoreCase) ? "Control fitosanitario" : "Mano de obra y labores";
        await _finanzas.RegistrarTransaccionAsync(new TransaccionFinanciera(
            id, Actividad.Fecha.ToDateTime(Actividad.Hora), TipoTransaccion.Egreso, categoria, $"{Actividad.Nombre} – {Actividad.Lote} · {Actividad.Cultivo}",
            Actividad.Costo, "actividad", $"ACT-{Actividad.Id.PadLeft(6, '0')}", string.IsNullOrEmpty(Actividad.Responsable) ? _usuario : Actividad.Responsable));
    }

    /// <summary>Con datos reales vuelve a leer la actividad: el backend recalcula costos, stock e historial.</summary>
    private async Task RecargarRealAsync()
    {
        if (!_datosReales)
        {
            return;
        }

        Actividad = await _servicio.ObtenerActividadAsync(Actividad.Id) ?? Actividad;
        await CargarAsync();
    }

    private async Task PersistirAsync(bool conReservas)
    {
        _detalle = _detalle with
        {
            Horas = Horas,
            TarifaHora = Tarifa,
            MotivoCambio = Motivo,
            Insumos = Insumos.Select(i => i.AModelo()).ToList(),
            Herramientas = HerramientasModelo.ToList(),
            Servicios = Servicios.Select(s => s.Servicio).ToList(),
            EvidenciasCargadas = Evidencias.Where(e => e.Cargada).Select(e => e.Leyenda).ToList(),
        };
        await _servicio.GuardarDetalleAsync(Actividad.Id, _detalle);
        if (conReservas && Actividad.Estado != EstadoActividad.Completada)
        {
            await _reservas.LiberarActividadAsync(Actividad.Id);
            await ReservasInventario.ReservarAsync(_reservas, Actividad, _detalle);
        }
    }

    private void ActualizarResumen()
    {
        ResumenInsumos = Insumos.Count.ToString(System.Globalization.CultureInfo.InvariantCulture);
        ResumenHerramientas = HerramientasModelo.Sum(h => Math.Max(h.Unidades, 1)).ToString(System.Globalization.CultureInfo.InvariantCulture);
        TotalInsumos = TextosActividades.Dinero(Insumos.Sum(i => i.CostoTotal));
        var estado = Actividad.Estado switch
        {
            EstadoActividad.Completada => new EstiloInsignia("Liberada", "#E0F2FE", "#0369A1"),
            EstadoActividad.EnProgreso => new EstiloInsignia("En uso", "#FEF3C7", "#92400E"),
            _ => new EstiloInsignia("Programada", "#E0F2FE", "#0369A1"),
        };
        Herramientas = HerramientasModelo.Select(h => new FilaHerramientaActividad(h, estado)).ToList();
        OnPropertyChanged(nameof(EstadoReservaInsumo));
    }
}

/// <summary>Opción del selector de "Nueva reserva" (insumo o herramienta) con su disponible.</summary>
public sealed record OpcionReserva(string ItemId, string Nombre, string Unidad, double Disponible)
{
    public string Texto => $"{Nombre} - Disponible {TextosActividades.Numero(Disponible)} {Unidad}";
}

/// <summary>Modal "Nueva reserva" (500 px) de insumos o herramientas.</summary>
public sealed partial class NuevaReservaViewModel : DialogoViewModel
{
    private readonly Action<OpcionReserva, double> _alGuardar;

    public NuevaReservaViewModel(Actividad actividad, IReadOnlyList<OpcionReserva> opciones, Action<OpcionReserva, double> alGuardar)
    {
        ArgumentNullException.ThrowIfNull(actividad);
        ArgumentNullException.ThrowIfNull(opciones);
        Opciones = opciones;
        _alGuardar = alGuardar;
        ItemId = opciones.FirstOrDefault()?.ItemId ?? string.Empty;
        Fecha = actividad.Fecha.ToDateTime(TimeOnly.MinValue);
        ActividadesOpciones = [new(string.Empty, "Sin actividad"), new(actividad.Id, actividad.Nombre)];
        ActividadId = actividad.Id;
        EsHerramienta = opciones.All(o => o.Unidad == "und");
    }

    public override double Ancho => 500;

    public bool EsHerramienta { get; }

    public string EtiquetaItem => EsHerramienta ? "Herramienta" : "Insumo";

    public IReadOnlyList<OpcionReserva> Opciones { get; }

    public IReadOnlyList<KeyValuePair<string, string>> ActividadesOpciones { get; }

    public IReadOnlyList<string> Estados { get; } = ["Activa", "En uso", "Cancelada"];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Unidad))]
    public partial string ItemId { get; set; }

    public string Unidad => Opciones.FirstOrDefault(o => o.ItemId == ItemId)?.Unidad ?? string.Empty;

    [ObservableProperty]
    public partial string Cantidad { get; set; } = string.Empty;

    [ObservableProperty]
    public partial DateTime? Fecha { get; set; }

    [ObservableProperty]
    public partial string ActividadId { get; set; }

    [ObservableProperty]
    public partial string Motivo { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string Estado { get; set; } = "Activa";

    [ObservableProperty]
    public partial string? Error { get; private set; }

    [RelayCommand]
    private void Guardar()
    {
        var opcion = Opciones.FirstOrDefault(o => o.ItemId == ItemId);
        var cantidad = TextosActividades.LeerNumero(Cantidad);
        if (opcion is null || cantidad <= 0 || cantidad > opcion.Disponible)
        {
            Error = opcion is not null && cantidad > opcion.Disponible
                ? "La cantidad supera el disponible del inventario."
                : "Indica una cantidad mayor que 0.";
            return;
        }

        Cerrar();
        _alGuardar(opcion, cantidad);
    }
}

/// <summary>Modal "Registrar uso real" (430 px).</summary>
public sealed partial class UsoRealViewModel(IReadOnlyList<string> insumos, Action<string, double, decimal> alGuardar) : DialogoViewModel
{
    public override double Ancho => 430;

    public IReadOnlyList<string> Insumos { get; } = insumos;

    [ObservableProperty]
    public partial string? Insumo { get; set; }

    [ObservableProperty]
    public partial string Usado { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string CostoUnitario { get; set; } = string.Empty;

    [RelayCommand]
    private void Guardar()
    {
        if (string.IsNullOrEmpty(Insumo))
        {
            return;
        }

        Cerrar();
        alGuardar(Insumo, TextosActividades.LeerNumero(Usado), (decimal)TextosActividades.LeerNumero(CostoUnitario));
    }
}

/// <summary>Modal "Agregar servicio o maquinaria" (460 px).</summary>
public sealed partial class ServicioActividadViewModel(Action<ServicioActividad> alGuardar) : DialogoViewModel
{
    public override double Ancho => 460;

    [ObservableProperty]
    public partial string Nombre { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string Proveedor { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string Horas { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string PrecioHora { get; set; } = string.Empty;

    [RelayCommand]
    private void Guardar()
    {
        if (string.IsNullOrWhiteSpace(Nombre))
        {
            return;
        }

        Cerrar();
        alGuardar(new ServicioActividad(
            Nombre.Trim(), string.IsNullOrWhiteSpace(Proveedor) ? "Sin asignar" : Proveedor.Trim(),
            TextosActividades.LeerNumero(Horas), (decimal)TextosActividades.LeerNumero(PrecioHora)));
    }
}

/// <summary>Modal "Editar actividad" (460 px): horas, precio por hora y descripción.</summary>
public sealed partial class EditarActividadViewModel : DialogoViewModel
{
    private readonly Func<double, decimal, string, Task> _alGuardar;

    public EditarActividadViewModel(Actividad actividad, double horas, decimal tarifa, Func<double, decimal, string, Task> alGuardar)
    {
        ArgumentNullException.ThrowIfNull(actividad);
        Subtitulo = $"{actividad.Nombre} · {actividad.Lote}";
        Horas = horas.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
        PrecioHora = tarifa.ToString(System.Globalization.CultureInfo.InvariantCulture);
        Descripcion = actividad.Descripcion;
        _alGuardar = alGuardar;
    }

    public override double Ancho => 460;

    public string Subtitulo { get; }

    [ObservableProperty]
    public partial string Horas { get; set; }

    [ObservableProperty]
    public partial string PrecioHora { get; set; }

    [ObservableProperty]
    public partial string Descripcion { get; set; }

    [RelayCommand]
    private async Task GuardarAsync()
    {
        Cerrar();
        await _alGuardar(TextosActividades.LeerNumero(Horas), (decimal)TextosActividades.LeerNumero(PrecioHora), Descripcion);
    }
}

/// <summary>Modal "Cambiar estado" (430 px) con el motivo del cambio.</summary>
public sealed partial class CambiarEstadoActividadViewModel(EstadoActividad actual, Func<EstadoActividad, string, Task> alGuardar) : DialogoViewModel
{
    public override double Ancho => 430;

    public IReadOnlyList<KeyValuePair<EstadoActividad, string>> Estados { get; } =
    [
        new(EstadoActividad.Pendiente, "Pendiente"),
        new(EstadoActividad.EnProgreso, "En progreso"),
        new(EstadoActividad.Completada, "Completada"),
    ];

    [ObservableProperty]
    public partial EstadoActividad Estado { get; set; } = actual;

    [ObservableProperty]
    public partial string Motivo { get; set; } = string.Empty;

    [RelayCommand]
    private async Task GuardarAsync()
    {
        Cerrar();
        await alGuardar(Estado, Motivo);
    }
}
