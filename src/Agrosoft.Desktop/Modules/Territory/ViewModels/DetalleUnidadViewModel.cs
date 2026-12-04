using Agrosoft.Core.Auth;
using Agrosoft.Core.Common;
using Agrosoft.Core.Security;
using Agrosoft.Core.Territory;
using Agrosoft.Core.Users;
using Agrosoft.Desktop.Navigation.Models;
using Agrosoft.Desktop.Navigation.Services;
using Agrosoft.Desktop.Shared;
using Agrosoft.Desktop.Shared.Controls;
using Agrosoft.Desktop.Shared.Services;
using Agrosoft.Desktop.Shared.ViewModels;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Agrosoft.Desktop.Modules.Territory.ViewModels;

/// <summary>Pestañas del detalle de unidad.</summary>
public enum PestanaDetalleUnidad
{
    Lotes,
    Cultivos,
    Mapa,
    Rotacion,
}

/// <summary>
/// Detalle de una unidad productiva (DetalleUnidad.tsx): cabecera con acciones por rol, indicadores,
/// pestañas y tabla jerárquica de lotes y sublotes.
/// Editar: Administrador y Encargado técnico. Eliminar y Activar/Desactivar: solo Administrador.
/// </summary>
public sealed partial class DetalleUnidadViewModel : PageViewModel
{
    private readonly ITerritorioService _territorio;
    private readonly INavigationService _navegacion;
    private readonly INotificador _notificador;
    private readonly IDialogService _dialogos;
    private readonly IContextoCultivo _contexto;

    // Los lotes empiezan expandidos, como expandedLots del prototipo.
    private readonly HashSet<string> _contraidos = [];
    private IReadOnlyList<Lote> _lotes = [];
    private IReadOnlyList<Sublote> _sublotes = [];
    private IReadOnlyList<Cultivo> _cultivos = [];
    private IReadOnlyList<PersonaResponsable> _personas = [];

    public DetalleUnidadViewModel(
        ITerritorioService territorio,
        ISessionService sesion,
        IPermissionService permisos,
        INavigationService navegacion,
        INotificador notificador,
        IDialogService dialogos,
        IContextoCultivo contexto,
        IOrigenDatos? origenDatos = null)
        : base(PageCatalog.Obtener(PageKey.DetalleUnidad))
    {
        ArgumentNullException.ThrowIfNull(sesion);
        ArgumentNullException.ThrowIfNull(permisos);
        _territorio = territorio;
        _navegacion = navegacion;
        _notificador = notificador;
        _dialogos = dialogos;
        _contexto = contexto;

        // En modo simulado los cambios solo viven en memoria (texto del prototipo); con la API quedan en PostgreSQL.
        var rol = sesion.SesionActual?.Usuario.Rol;
        PuedeCrear = rol is { } c && permisos.Puede(c, ModuloSistema.Territorio, AccionPermiso.Crear);
        PuedeEditar = rol is { } e && permisos.Puede(e, ModuloSistema.Territorio, AccionPermiso.Editar);
        EsAdministrador = rol == Rol.Administrador;
    }

    public bool PuedeCrear { get; }

    public bool PuedeEditar { get; }

    /// <summary>Eliminar y Activar/Desactivar (isAdmin en el prototipo).</summary>
    public bool EsAdministrador { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(InsigniaEstado), nameof(TextoCambiarEstado), nameof(TextoResponsable))]
    public partial UnidadProductiva? Unidad { get; private set; }

    /// <summary>En el detalle solo se distingue Activa / Inactiva.</summary>
    public EstiloInsignia InsigniaEstado => EstilosTerritorio.Unidad(
        Unidad?.Estado == EstadoUnidad.Inactiva ? EstadoUnidad.Inactiva : EstadoUnidad.Activa);

    public string TextoCambiarEstado => Unidad?.Estado == EstadoUnidad.Inactiva ? "Activar" : "Desactivar";

    public string TextoResponsable =>
        $"Responsable: {(string.IsNullOrWhiteSpace(Unidad?.Responsable) ? "Sin asignar" : Unidad.Responsable)}";

    [ObservableProperty]
    public partial string Lotes { get; private set; } = "0";

    [ObservableProperty]
    public partial string Sublotes { get; private set; } = "0";

    [ObservableProperty]
    public partial string CultivosActivos { get; private set; } = "0";

    [ObservableProperty]
    public partial string AreaTotal { get; private set; } = "0";

    [ObservableProperty]
    public partial PestanaDetalleUnidad Pestana { get; set; }

    /// <summary>Filas de la tabla "Lotes y sublotes": cada lote seguido de sus sublotes si está expandido.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<FilaArea> Filas { get; private set; } = [];

    /// <summary>Tarjetas de la pestaña Cultivos.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<TarjetaCultivo> Tarjetas { get; private set; } = [];

    /// <summary>Cuadrícula de la pestaña Cultivos: las tarjetas y, si el rol puede crear, la tarjeta punteada "Agregar cultivo".</summary>
    [ObservableProperty]
    public partial IReadOnlyList<object> ElementosCultivos { get; private set; } = [];

    /// <summary>Filas de "Rotación de cultivos", de la siembra más reciente a la más antigua.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<FilaRotacion> Rotacion { get; private set; } = [];

    /// <summary>Nombres de los lotes dibujados en la pestaña Mapa.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<string> LotesMapa { get; private set; } = [];

    /// <summary>Nombres de los sublotes dibujados en la pestaña Mapa (el prototipo muestra hasta 4).</summary>
    [ObservableProperty]
    public partial IReadOnlyList<string> SublotesMapa { get; private set; } = [];

    /// <summary>Pantalla secundaria abierta en lugar del detalle (por ejemplo "Editar unidad"), o null.</summary>
    [ObservableProperty]
    public partial object? Subpantalla { get; private set; }

    public override async Task CargarAsync(CancellationToken cancellationToken = default)
    {
        var id = Parametro switch
        {
            string texto => texto,
            AbrirDetalleUnidad abrir => abrir.UnidadId,
            _ => null,
        };
        var unidad = id is null ? null : await _territorio.ObtenerUnidadAsync(id, cancellationToken);
        // Igual que el prototipo: si la unidad no existe se muestra la primera.
        unidad ??= (await _territorio.ObtenerUnidadesAsync(cancellationToken)).FirstOrDefault();
        if (Parametro is AbrirDetalleUnidad { Pestana: var pestana })
        {
            Pestana = pestana;
        }

        if (unidad is null)
        {
            return;
        }

        Unidad = unidad;
        _lotes = await _territorio.ObtenerLotesAsync(unidad.Id, cancellationToken);
        _sublotes = await _territorio.ObtenerSublotesAsync(unidad.Id, cancellationToken);
        _cultivos = await _territorio.ObtenerCultivosAsync(unidad.Id, cancellationToken);
        _personas = await _territorio.ObtenerResponsablesAsync(cancellationToken);
        Recalcular();
    }

    [RelayCommand]
    private void AlternarLote(FilaArea? fila)
    {
        if (fila is null || fila.EsSublote)
        {
            return;
        }

        if (!_contraidos.Remove(fila.Id))
        {
            _contraidos.Add(fila.Id);
        }

        ConstruirFilas();
    }

    [RelayCommand]
    private void VerMapa() => Pestana = PestanaDetalleUnidad.Mapa;

    [RelayCommand]
    private async Task EditarUnidadAsync()
    {
        if (!PuedeEditar || Unidad is null)
        {
            return;
        }

        var responsables = await _territorio.ObtenerResponsablesAsync();
        Subpantalla = new UnidadFormularioViewModel(responsables, Unidad, async actualizada =>
        {
            Unidad = await _territorio.GuardarUnidadAsync(actualizada);
            Subpantalla = null;
            _notificador.Mostrar("Unidad actualizada correctamente.");
        }, () => Subpantalla = null);
    }

    [RelayCommand]
    private async Task CambiarEstadoUnidadAsync()
    {
        if (!EsAdministrador || Unidad is null)
        {
            return;
        }

        var nuevo = Unidad.Estado == EstadoUnidad.Inactiva
            ? EstadoUnidad.Activa
            : EstadoUnidad.Inactiva;
        Unidad = await _territorio.GuardarUnidadAsync(Unidad with { Estado = nuevo });
    }

    [RelayCommand]
    private void EliminarUnidad()
    {
        if (!EsAdministrador || Unidad is not { } unidad)
        {
            return;
        }

        _dialogos.Abrir(new EliminarRegistroViewModel(
            TipoRegistroTerritorio.Unidad,
            unidad.Nombre,
            () => _territorio.EliminarUnidadAsync(unidad.Id),
            () =>
            {
                _navegacion.NavegarA(PageKey.Unidades);
                _notificador.Mostrar("Unidad eliminada");
            }));
    }

    [RelayCommand]
    private void EliminarFila(FilaArea? fila)
    {
        if (!EsAdministrador || fila is null)
        {
            return;
        }

        var tipo = fila.EsSublote ? TipoRegistroTerritorio.Sublote : TipoRegistroTerritorio.Lote;
        _dialogos.Abrir(new EliminarRegistroViewModel(
            tipo,
            fila.Nombre,
            () => fila.EsSublote ? _territorio.EliminarSubloteAsync(fila.Id) : _territorio.EliminarLoteAsync(fila.Id),
            () =>
            {
                if (fila.EsSublote)
                {
                    _sublotes = _sublotes.Where(s => s.Id != fila.Id).ToList();
                }
                else
                {
                    _lotes = _lotes.Where(l => l.Id != fila.Id).ToList();
                }

                Recalcular();
                _notificador.Mostrar(fila.EsSublote ? "Sublote eliminado" : "Lote eliminado");
            }));
    }

    [RelayCommand]
    private void AgregarLote() => AbrirFormularioLote(null);

    [RelayCommand]
    private void EditarLote(FilaArea? fila)
    {
        if (fila is { EsSublote: false } && _lotes.FirstOrDefault(l => l.Id == fila.Id) is { } lote)
        {
            AbrirFormularioLote(lote);
        }
    }

    /// <summary>"+ Sublote" de una fila de lote: solo con lotes activos.</summary>
    [RelayCommand]
    private void AgregarSublote(FilaArea? fila)
    {
        if (!PuedeCrear || Unidad is not { } unidad || fila is not { EsSublote: false, EsActivo: true })
        {
            return;
        }

        Subpantalla = new SubloteFormularioViewModel(unidad, _lotes, fila.Id, GuardarSubloteAsync, CerrarSubpantalla);
    }

    [RelayCommand]
    private void AgregarCultivo() => AbrirFormularioCultivo(null, null);

    private void AbrirFormularioLote(Lote? lote)
    {
        if (Unidad is not { } unidad || (lote is null ? !PuedeCrear : !PuedeEditar))
        {
            return;
        }

        Subpantalla = new LoteFormularioViewModel(unidad, lote, GuardarLoteAsync, CerrarSubpantalla);
    }

    private void AbrirFormularioCultivo(string? loteId, string? subloteId)
    {
        if (!PuedeCrear || Unidad is not { } unidad)
        {
            return;
        }

        Subpantalla = new CultivoFormularioViewModel(
            unidad, _lotes, _sublotes, _personas, loteId, subloteId, DateOnly.FromDateTime(DateTime.Today),
            GuardarCultivoAsync, CerrarSubpantalla);
    }

    private void CerrarSubpantalla() => Subpantalla = null;

    private async Task GuardarLoteAsync(Lote lote)
    {
        var guardado = await _territorio.GuardarLoteAsync(lote);
        _lotes = _lotes.Any(l => l.Id == guardado.Id)
            ? _lotes.Select(l => l.Id == guardado.Id ? guardado : l).ToList()
            : [.. _lotes, guardado];
        Subpantalla = null;
        Pestana = PestanaDetalleUnidad.Lotes;
        Recalcular();
        _notificador.Mostrar("Lote guardado correctamente.");
    }

    private async Task GuardarSubloteAsync(Sublote sublote)
    {
        var guardado = await _territorio.GuardarSubloteAsync(sublote);
        _sublotes = [.. _sublotes, guardado];
        _contraidos.Remove(guardado.LoteId);
        Subpantalla = null;
        Pestana = PestanaDetalleUnidad.Lotes;
        Recalcular();
        _notificador.Mostrar("Sublote guardado correctamente.");

        // Solo se ofrece un cultivo si el sublote queda activo (los cultivos solo van en sublotes activos).
        if (guardado.Estado == EstadoArea.Activo)
        {
            _dialogos.Abrir(new SubloteGuardadoViewModel(PuedeCrear, () => AbrirFormularioCultivo(guardado.LoteId, guardado.Id)));
        }
    }

    private async Task GuardarCultivoAsync(Cultivo cultivo)
    {
        var guardado = await _territorio.GuardarCultivoAsync(cultivo);
        _cultivos = [guardado, .. _cultivos];
        Subpantalla = null;
        Pestana = PestanaDetalleUnidad.Cultivos;
        Recalcular();
        _notificador.Mostrar("Cultivo guardado correctamente.");
    }

    [RelayCommand]
    private void VerCultivo(TarjetaCultivo? tarjeta)
    {
        if (tarjeta is null)
        {
            return;
        }

        _dialogos.Abrir(new DetalleCultivoViewModel(tarjeta, PuedeEditar, ReabrirAsync, TrabajarConCultivoAsync));
    }

    /// <summary>
    /// "Finalizar": abre Cosechas con el cultivo para registrar su cosecha (finishCrop del prototipo).
    /// Si hay un cultivo activo, el contexto pasa a este cultivo para que Cosechas lo muestre.
    /// </summary>
    [RelayCommand]
    private async Task FinalizarCultivoAsync(TarjetaCultivo? tarjeta)
    {
        if (!PuedeEditar || tarjeta is null || tarjeta.EstaFinalizado || Unidad is not { } unidad)
        {
            return;
        }

        var cultivo = tarjeta.Origen;
        var lote = _lotes.FirstOrDefault(l => l.Id == cultivo.LoteId);
        var sublote = _sublotes.FirstOrDefault(s => s.Id == cultivo.SubloteId);
        var pendiente = new CosechaPendiente(
            cultivo.Id, cultivo.Nombre, unidad.Id, unidad.Nombre,
            cultivo.LoteId, lote?.Nombre ?? "Sin lote",
            cultivo.SubloteId ?? string.Empty, sublote?.Nombre ?? "Sin sublote");
        if (_contexto.HayCultivoActivo)
        {
            await _contexto.SeleccionarAsync(cultivo.Id);
        }

        _navegacion.NavegarA(PageKey.Cosechas, pendiente);
    }

    [RelayCommand]
    private Task ReabrirCultivoAsync(TarjetaCultivo? tarjeta) =>
        tarjeta is null || !PuedeEditar || !tarjeta.EstaFinalizado ? Task.CompletedTask : ReabrirAsync(tarjeta);

    [RelayCommand]
    private void EliminarCultivo(TarjetaCultivo? tarjeta)
    {
        if (!EsAdministrador || tarjeta is null)
        {
            return;
        }

        _dialogos.Abrir(new EliminarRegistroViewModel(
            TipoRegistroTerritorio.Cultivo,
            tarjeta.Nombre,
            () => _territorio.EliminarCultivoAsync(tarjeta.Id),
            () =>
            {
                _cultivos = _cultivos.Where(c => c.Id != tarjeta.Id).ToList();
                Recalcular();
                _notificador.Mostrar("Cultivo eliminado");
            }));
    }

    private async Task ReabrirAsync(TarjetaCultivo tarjeta)
    {
        var reabierto = await _territorio.GuardarCultivoAsync(
            tarjeta.Origen with { Estado = EstadoCultivo.Activo, FechaFinalizacion = null });
        _cultivos = _cultivos.Select(c => c.Id == reabierto.Id ? reabierto : c).ToList();
        Recalcular();
        _notificador.Mostrar("Cultivo reabierto: ya puedes trabajar con él");
    }

    /// <summary>"Trabajar con este cultivo": lo deja como cultivo activo y abre Actividades (onWork del prototipo).</summary>
    private async Task TrabajarConCultivoAsync(TarjetaCultivo tarjeta)
    {
        if (await _contexto.SeleccionarAsync(tarjeta.Id))
        {
            _navegacion.NavegarA(PageKey.Actividades);
        }
    }

    private void Recalcular()
    {
        if (Unidad is not { } unidad)
        {
            return;
        }

        // Mismos cálculos que el prototipo: con registros propios se cuentan; si no, se usan los totales de la unidad.
        Lotes = (_lotes.Count > 0 ? _lotes.Count : unidad.LotesRegistrados).ToString(FormatoCo.Cultura);
        Sublotes = (_sublotes.Count > 0 ? _sublotes.Count : unidad.SublotesRegistrados).ToString(FormatoCo.Cultura);
        CultivosActivos = (_cultivos.Count > 0
            ? _cultivos.Count(c => c.Estado is EstadoCultivo.Activo or EstadoCultivo.EnDesarrollo)
            : unidad.CultivosActivos).ToString(FormatoCo.Cultura);
        AreaTotal = FormatoCo.Numero(_lotes.Count > 0 ? _lotes.Sum(l => l.AreaHa) : unidad.AreaHa, 2, 3);
        ConstruirFilas();
        ConstruirCultivos();
    }

    private void ConstruirFilas()
    {
        var filas = new List<FilaArea>();
        foreach (var lote in _lotes)
        {
            var hijos = _sublotes.Where(s => s.LoteId == lote.Id).ToList();
            var expandido = !_contraidos.Contains(lote.Id);
            filas.Add(new FilaArea(lote.Id, lote.Nombre, false, expandido, "Lote",
                FormatoCo.Numero(lote.AreaM2), FormatoCo.Numero(lote.AreaHa), hijos.Count.ToString(FormatoCo.Cultura),
                EstilosTerritorio.Area(lote.Estado), lote.Estado == EstadoArea.Activo)
            {
                PuedeEditarFila = PuedeEditar,
                PuedeAgregarSublote = PuedeCrear,
            });
            if (expandido)
            {
                filas.AddRange(hijos.Select(s => new FilaArea(s.Id, s.Nombre, true, false, "Sublote",
                    FormatoCo.Numero(s.AreaM2), FormatoCo.Numero(s.AreaHa), "—",
                    EstilosTerritorio.Area(s.Estado), s.Estado == EstadoArea.Activo)));
            }
        }

        Filas = filas;
    }

    private void ConstruirCultivos()
    {
        string NombreLote(string id) => _lotes.FirstOrDefault(l => l.Id == id)?.Nombre ?? "—";

        Tarjetas = _cultivos.Select(c =>
        {
            var sublote = _sublotes.FirstOrDefault(s => s.Id == c.SubloteId);
            var encargado = _personas.FirstOrDefault(p => p.Id == c.EncargadoId)?.NombreCompleto ?? "Sin asignar";
            return new TarjetaCultivo(c, NombreLote(c.LoteId), sublote?.Nombre, encargado);
        }).ToList();

        Rotacion = _cultivos
            .OrderByDescending(c => c.FechaSiembra)
            .Select(c => new FilaRotacion(
                NombreLote(c.LoteId),
                c.Nombre,
                FormatoCo.Fecha(c.FechaSiembra),
                c.FechaFinalizacion is { } fin ? FormatoCo.Fecha(fin) : "Sin definir",
                EstilosTerritorio.CultivoRotacion(c.Estado)))
            .ToList();

        ElementosCultivos = PuedeCrear ? [.. Tarjetas, AgregarCultivoTarjeta.Instancia] : [.. Tarjetas];
        LotesMapa = _lotes.Select(l => l.Nombre).ToList();
        SublotesMapa = _sublotes.Take(4).Select(s => s.Nombre).ToList();
    }
}

/// <summary>Parámetro para abrir el detalle en una pestaña concreta (agrosoft_territory_return_tab del prototipo).</summary>
public sealed record AbrirDetalleUnidad(string UnidadId, PestanaDetalleUnidad Pestana);

/// <summary>Tarjeta de la pestaña Cultivos.</summary>
public sealed record TarjetaCultivo(Cultivo Origen, string Lote, string? Sublote, string Encargado)
{
    public string Id => Origen.Id;

    public string Nombre => Origen.Nombre;

    public string Tipo => Origen.Tipo;

    public EstiloInsignia Estado => EstilosTerritorio.Cultivo(Origen.Estado);

    public bool EstaFinalizado => Origen.Estado == EstadoCultivo.Finalizado;

    public string Ubicacion => Sublote is null ? Lote : $"{Lote} · {Sublote}";

    public string SubloteDetalle => Sublote ?? "Sin sublote";

    public string Siembra => FormatoCo.Fecha(Origen.FechaSiembra);

    public string Finalizacion => Origen.FechaFinalizacion is { } fin ? FormatoCo.Fecha(fin) : "Sin definir";

    public string Costo => FormatoCo.Moneda(Origen.CostoTotal);

    public string Descripcion => Origen.Descripcion;

    /// <summary>Ruta de la imagen del cultivo, o null para mostrar el ícono.</summary>
    public string? Imagen => string.IsNullOrEmpty(Origen.Imagen) ? null : Origen.Imagen;

    public TarjetaCultivo Reabierto() => this with { Origen = Origen with { Estado = EstadoCultivo.Activo, FechaFinalizacion = null } };
}

/// <summary>Tarjeta punteada "Agregar cultivo" al final de la cuadrícula de cultivos.</summary>
public sealed class AgregarCultivoTarjeta
{
    public static AgregarCultivoTarjeta Instancia { get; } = new();

    private AgregarCultivoTarjeta()
    {
    }
}

/// <summary>Fila de la tabla "Rotación de cultivos".</summary>
public sealed record FilaRotacion(string Lote, string Cultivo, string Siembra, string Finalizacion, EstiloInsignia Estado);

/// <summary>Fila de la tabla "Lotes y sublotes".</summary>
public sealed record FilaArea(
    string Id,
    string Nombre,
    bool EsSublote,
    bool EstaExpandido,
    string Tipo,
    string AreaM2,
    string AreaHa,
    string Sublotes,
    EstiloInsignia Estado,
    bool EsActivo)
{
    public string TextoAlternar => $"{(EstaExpandido ? "Contraer" : "Expandir")} {Nombre}";

    /// <summary>Botón "Editar" (solo lotes, rol con permiso de edición).</summary>
    public bool PuedeEditarFila { get; init; }

    /// <summary>Botón "+ Sublote" (solo lotes, rol con permiso de creación; deshabilitado si el lote está inactivo).</summary>
    public bool PuedeAgregarSublote { get; init; }
}
