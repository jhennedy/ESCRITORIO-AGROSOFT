using System.Collections.ObjectModel;
using System.Globalization;
using Agrosoft.Core.Activities;
using Agrosoft.Core.Territory;
using Agrosoft.Desktop.Shared.ViewModels;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Agrosoft.Desktop.Modules.Activities.ViewModels;

/// <summary>Fila "Insumos a reservar" del formulario.</summary>
public sealed partial class FilaReservaInsumo : ObservableObject
{
    private readonly Func<string, double> _disponible;

    public FilaReservaInsumo(IReadOnlyList<InsumoReservable> opciones, Func<string, double> disponible)
    {
        Opciones = opciones;
        _disponible = disponible;
        ItemId = opciones[0].ItemId;
    }

    public IReadOnlyList<InsumoReservable> Opciones { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Item), nameof(Unidad), nameof(Disponible), nameof(DisponibleTexto), nameof(Invalida))]
    public partial string ItemId { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Invalida))]
    public partial string Cantidad { get; set; } = string.Empty;

    public InsumoReservable Item => Opciones.First(o => o.ItemId == ItemId);

    public string Unidad => Item.Unidad;

    public double Disponible => _disponible(ItemId);

    public string DisponibleTexto => $"{TextosActividades.Numero(Disponible)} {Unidad}";

    public double CantidadValor => TextosActividades.LeerNumero(Cantidad);

    public bool Invalida => CantidadValor < 0 || CantidadValor > Disponible;

    partial void OnItemIdChanged(string value) => Cantidad = string.Empty;
}

/// <summary>Fila "Herramientas y maquinaria" del formulario.</summary>
public sealed partial class FilaReservaHerramienta : ObservableObject
{
    private readonly Func<string, int> _disponible;

    public FilaReservaHerramienta(IReadOnlyList<HerramientaReservable> opciones, Func<string, int> disponible)
    {
        Opciones = opciones;
        _disponible = disponible;
        ItemId = opciones[0].ItemId;
    }

    public IReadOnlyList<HerramientaReservable> Opciones { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Item), nameof(Disponible), nameof(DisponibleTexto), nameof(Invalida))]
    public partial string ItemId { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Invalida))]
    public partial string Unidades { get; set; } = "1";

    [ObservableProperty]
    public partial string Horas { get; set; } = string.Empty;

    public HerramientaReservable Item => Opciones.First(o => o.ItemId == ItemId);

    public int Disponible => _disponible(ItemId);

    public string DisponibleTexto => $"{Disponible} de {Item.Total} und";

    public int UnidadesValor => (int)TextosActividades.LeerNumero(Unidades);

    public bool Invalida => UnidadesValor < 0 || UnidadesValor > Disponible;

    partial void OnItemIdChanged(string value) => Unidades = "1";
}

/// <summary>Fila "Responsables" del formulario.</summary>
public sealed partial class FilaResponsable : ObservableObject
{
    private readonly Action _alCambiar;

    public FilaResponsable(Action alCambiar, string persona = "Laura Gómez")
    {
        _alCambiar = alCambiar;
        Persona = persona;
    }

    [ObservableProperty]
    public partial string Persona { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CostoTexto))]
    public partial string Horas { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CostoTexto))]
    public partial string PrecioHora { get; set; } = string.Empty;

    public decimal Costo => (decimal)TextosActividades.LeerNumero(Horas) * (decimal)TextosActividades.LeerNumero(PrecioHora);

    public string CostoTexto => TextosActividades.Dinero(Costo);

    partial void OnHorasChanged(string value) => _alCambiar();

    partial void OnPrecioHoraChanged(string value) => _alCambiar();
}

/// <summary>
/// Modal "Registrar actividad" (680 px): datos generales, insumos a reservar, herramientas y maquinaria, responsables y,
/// si el tipo es Cosecha, los datos de cosecha. Con un cultivo activo, lote, sublote y cultivo quedan bloqueados.
/// </summary>
public sealed partial class ActividadFormularioViewModel : DialogoViewModel
{
    private readonly ContextoCultivo? _cultivo;
    private readonly Func<Actividad, DetalleActividad, Task> _alGuardar;

    public ActividadFormularioViewModel(
        ContextoCultivo? cultivo, IReadOnlyList<InsumoReservable> insumos, IReadOnlyList<HerramientaReservable> herramientas,
        Func<Actividad, DetalleActividad, Task> alGuardar, OpcionesActividad? opciones = null)
    {
        ArgumentNullException.ThrowIfNull(insumos);
        opciones ??= OpcionesActividad.Prototipo;
        Lotes = opciones.Lotes;
        Sublotes = opciones.Sublotes;
        Cultivos = opciones.Cultivos;
        Personal = opciones.Personal;
        ArgumentNullException.ThrowIfNull(herramientas);
        _cultivo = cultivo;
        _alGuardar = alGuardar;
        InsumosReservables = insumos;
        HerramientasReservables = herramientas;
        Lote = cultivo?.LoteNombre ?? string.Empty;
        Sublote = cultivo is null ? "Sin sublote" : cultivo.SubloteNombre ?? "Sin sublote";
        CultivoNombre = cultivo?.CultivoNombre ?? string.Empty;
        // Con datos reales el inventario puede estar vacío: sin opciones no hay filas que reservar.
        if (insumos.Count > 0)
        {
            FilasInsumos.Add(NuevaFilaInsumo());
        }

        if (herramientas.Count > 0)
        {
            FilasHerramientas.Add(NuevaFilaHerramienta());
        }

        Responsables.Add(NuevoResponsable());
        FilasInsumos.CollectionChanged += (_, _) => QuitarInsumoCommand.NotifyCanExecuteChanged();
        FilasHerramientas.CollectionChanged += (_, _) => QuitarHerramientaCommand.NotifyCanExecuteChanged();
        Responsables.CollectionChanged += (_, _) =>
        {
            QuitarResponsableCommand.NotifyCanExecuteChanged();
            ActualizarTotales();
        };
    }

    public override double Ancho => 680;

    public IReadOnlyList<InsumoReservable> InsumosReservables { get; }

    public IReadOnlyList<HerramientaReservable> HerramientasReservables { get; }

    public bool Bloqueado => _cultivo is not null;

    public IReadOnlyList<string> Tipos { get; } = ["Mantenimiento", "Monitoreo", "Fertilización", "Siembra", "Cosecha"];

    public IReadOnlyList<KeyValuePair<EstadoActividad, string>> Estados { get; } =
    [
        new(EstadoActividad.Pendiente, "Pendiente"),
        new(EstadoActividad.EnProgreso, "En progreso"),
        new(EstadoActividad.Completada, "Completada"),
    ];

    public IReadOnlyList<string> Lotes { get; }

    public IReadOnlyList<string> Sublotes { get; }

    public IReadOnlyList<string> Cultivos { get; }

    public IReadOnlyList<string> Personal { get; }

    private FilaResponsable NuevoResponsable() => new(ActualizarTotales, Personal.FirstOrDefault() ?? string.Empty);

    [ObservableProperty]
    public partial string Nombre { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(EsCosecha))]
    public partial string Tipo { get; set; } = "Mantenimiento";

    public bool EsCosecha => Tipo == "Cosecha";

    [ObservableProperty]
    public partial string Subtipo { get; set; } = string.Empty;

    [ObservableProperty]
    public partial EstadoActividad Estado { get; set; } = EstadoActividad.Pendiente;

    [ObservableProperty]
    public partial string Lote { get; set; }

    [ObservableProperty]
    public partial string Sublote { get; set; }

    [ObservableProperty]
    public partial string CultivoNombre { get; set; }

    [ObservableProperty]
    public partial DateTime? Fecha { get; set; }

    [ObservableProperty]
    public partial string Hora { get; set; } = "07:00";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CostoManoObra))]
    public partial string Horas { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CostoManoObra))]
    public partial string PrecioHora { get; set; } = string.Empty;

    public string CostoManoObra => TextosActividades.Dinero((decimal)TextosActividades.LeerNumero(Horas) * (decimal)TextosActividades.LeerNumero(PrecioHora));

    [ObservableProperty]
    public partial string Plantas { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string Descripcion { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string ProductoCosechado { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string KilosCosechados { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string PlantasCosechadas { get; set; } = string.Empty;

    public ObservableCollection<FilaReservaInsumo> FilasInsumos { get; } = [];

    public ObservableCollection<FilaReservaHerramienta> FilasHerramientas { get; } = [];

    public ObservableCollection<FilaResponsable> Responsables { get; } = [];

    [ObservableProperty]
    public partial string TotalManoObra { get; private set; } = TextosActividades.Dinero(0);

    [ObservableProperty]
    public partial string? Error { get; private set; }

    private FilaReservaInsumo NuevaFilaInsumo() => new(InsumosReservables, id => InsumosReservables.First(i => i.ItemId == id).Disponible);

    private FilaReservaHerramienta NuevaFilaHerramienta() => new(HerramientasReservables, id => HerramientasReservables.First(h => h.ItemId == id).Disponible);

    private void ActualizarTotales() => TotalManoObra = TextosActividades.Dinero(Responsables.Sum(r => r.Costo));

    [RelayCommand]
    private void AgregarInsumo()
    {
        if (InsumosReservables.Count > 0)
        {
            FilasInsumos.Add(NuevaFilaInsumo());
        }
    }

    private bool HayVariosInsumos(FilaReservaInsumo? fila) => FilasInsumos.Count > 1;

    [RelayCommand(CanExecute = nameof(HayVariosInsumos))]
    private void QuitarInsumo(FilaReservaInsumo? fila)
    {
        if (fila is not null && FilasInsumos.Count > 1)
        {
            FilasInsumos.Remove(fila);
        }
    }

    [RelayCommand]
    private void AgregarHerramienta()
    {
        if (HerramientasReservables.Count > 0)
        {
            FilasHerramientas.Add(NuevaFilaHerramienta());
        }
    }

    private bool HayVariasHerramientas(FilaReservaHerramienta? fila) => FilasHerramientas.Count > 1;

    [RelayCommand(CanExecute = nameof(HayVariasHerramientas))]
    private void QuitarHerramienta(FilaReservaHerramienta? fila)
    {
        if (fila is not null && FilasHerramientas.Count > 1)
        {
            FilasHerramientas.Remove(fila);
        }
    }

    [RelayCommand]
    private void AgregarResponsable() => Responsables.Add(NuevoResponsable());

    private bool HayVariosResponsables(FilaResponsable? fila) => Responsables.Count > 1;

    [RelayCommand(CanExecute = nameof(HayVariosResponsables))]
    private void QuitarResponsable(FilaResponsable? fila)
    {
        if (fila is not null && Responsables.Count > 1)
        {
            Responsables.Remove(fila);
        }
    }

    /// <summary>"Registrar y reservar" (programActivity).</summary>
    [RelayCommand]
    private async Task GuardarAsync()
    {
        var lote = _cultivo?.LoteNombre ?? Lote;
        var cultivo = _cultivo?.CultivoNombre ?? CultivoNombre;
        if (string.IsNullOrWhiteSpace(Nombre) || string.IsNullOrWhiteSpace(lote) || string.IsNullOrWhiteSpace(cultivo) || Fecha is null)
        {
            Error = "Completa el nombre, lote, cultivo y fecha de la actividad.";
            return;
        }

        // Una misma referencia en varias filas suma su cantidad.
        var excedeInsumo = FilasInsumos.GroupBy(f => f.ItemId).Any(g => g.Any(f => f.CantidadValor < 0) || g.Sum(f => f.CantidadValor) > g.First().Disponible);
        var excedeHerramienta = FilasHerramientas.GroupBy(f => f.ItemId).Any(g => g.Any(f => f.UnidadesValor < 0) || g.Sum(f => f.UnidadesValor) > g.First().Disponible);
        if (excedeInsumo || excedeHerramienta)
        {
            Error = "Una cantidad reservada supera la disponibilidad del inventario.";
            return;
        }

        var hora = TimeOnly.TryParseExact(Hora.Trim(), ["HH:mm", "H:mm"], CultureInfo.InvariantCulture, DateTimeStyles.None, out var h) ? h : new TimeOnly(7, 0);
        var insumos = FilasInsumos.Where(f => f.CantidadValor > 0).Select(f => new InsumoActividad(
            f.Item.Nombre, f.CantidadValor, 0, f.Item.Unidad, f.Item.CostoUnitario, f.Item.Almacen, f.Disponible - f.CantidadValor)).ToList();
        var herramientas = FilasHerramientas.Where(f => f.UnidadesValor > 0).Select(f => new HerramientaActividad(
            f.Item.Nombre, f.Item.Tipo, TextosActividades.LeerNumero(f.Horas), 0, f.UnidadesValor, f.Item.Almacen)).ToList();
        var responsables = Responsables.Select((r, i) => new ResponsableActividad(
            r.Persona, TextosActividades.LeerNumero(r.Horas), (decimal)TextosActividades.LeerNumero(r.PrecioHora),
            i == 0 ? "Responsable principal" : "Personal de apoyo")).ToList();
        var totalResponsables = responsables.Sum(r => r.Costo);
        var subtipo = string.IsNullOrWhiteSpace(Subtipo) ? "General" : Subtipo.Trim();
        var actividad = new Actividad(
            string.Empty, Nombre.Trim(), _cultivo?.UnidadId ?? "3", _cultivo?.UnidadNombre ?? "Pancoger", lote, cultivo, Tipo, subtipo,
            DateOnly.FromDateTime(Fecha.Value), hora, responsables.FirstOrDefault()?.Nombre ?? "Sin asignar",
            string.IsNullOrWhiteSpace(Descripcion) ? "Actividad de campo programada." : Descripcion.Trim(),
            insumos.Select(i => i.Nombre).ToList(), herramientas.Select(t => t.Nombre).ToList(), 0, Estado, totalResponsables,
            _cultivo?.LoteId, _cultivo?.SubloteId, _cultivo?.CultivoId);
        var detalle = new DetalleActividad(
            TextosActividades.LeerNumero(Horas), (int)TextosActividades.LeerNumero(Plantas), (decimal)TextosActividades.LeerNumero(PrecioHora),
            "Programación inicial", responsables, new CostosActividad(totalResponsables, 0, 0, 0), insumos, herramientas,
            [new ServicioActividad("Sin servicio asociado", "—", 0, 0)], "Antes de la actividad", "Después de la actividad", []);
        Error = null;
        Cerrar();
        await _alGuardar(actividad, detalle);
    }
}
