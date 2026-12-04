using Agrosoft.Core.Auth;
using Agrosoft.Core.Common;
using Agrosoft.Core.Security;
using Agrosoft.Core.Territory;
using Agrosoft.Desktop.Navigation.Models;
using Agrosoft.Desktop.Navigation.Services;
using Agrosoft.Desktop.Shared;
using Agrosoft.Desktop.Shared.Controls;
using Agrosoft.Desktop.Shared.Services;
using Agrosoft.Desktop.Shared.ViewModels;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Agrosoft.Desktop.Modules.Territory.ViewModels;

/// <summary>
/// Territorio y Cultivos: tarjetas de unidades productivas y formulario "Nueva unidad productiva"
/// (UnidadesProductivas.tsx). Crear unidades: Administrador y Encargado técnico.
/// </summary>
public sealed partial class UnidadesViewModel : PageViewModel
{
    private readonly ITerritorioService _territorio;
    private readonly INavigationService _navegacion;
    private readonly INotificador _notificador;

    public UnidadesViewModel(
        ITerritorioService territorio,
        ISessionService sesion,
        IPermissionService permisos,
        INavigationService navegacion,
        INotificador notificador,
        IOrigenDatos? origenDatos = null)
        : base(PageCatalog.Obtener(PageKey.Unidades))
    {
        ArgumentNullException.ThrowIfNull(sesion);
        ArgumentNullException.ThrowIfNull(permisos);
        _territorio = territorio;
        _navegacion = navegacion;
        _notificador = notificador;

        // En modo simulado los cambios solo viven en memoria (texto del prototipo); con la API quedan en PostgreSQL.
        var rol = sesion.SesionActual?.Usuario.Rol;
        PuedeCrear = rol is { } r && permisos.Puede(r, ModuloSistema.Territorio, AccionPermiso.Crear);
    }

    public bool PuedeCrear { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(NoHayUnidades))]
    public partial IReadOnlyList<UnidadTarjeta> Unidades { get; private set; } = [];

    public bool NoHayUnidades => Unidades.Count == 0;

    /// <summary>Formulario abierto ("Nueva unidad productiva"), o null en la vista de tarjetas.</summary>
    [ObservableProperty]
    public partial UnidadFormularioViewModel? Formulario { get; private set; }

    public override async Task CargarAsync(CancellationToken cancellationToken = default)
    {
        var unidades = await _territorio.ObtenerUnidadesAsync(cancellationToken);
        Unidades = unidades.Select(UnidadTarjeta.Desde).ToList();
    }

    [RelayCommand]
    private async Task NuevaUnidadAsync()
    {
        if (!PuedeCrear)
        {
            return;
        }

        var responsables = await _territorio.ObtenerResponsablesAsync();
        Formulario = new UnidadFormularioViewModel(responsables, null, GuardarAsync, () => Formulario = null);
    }

    [RelayCommand]
    private void VerDetalle(string? unidadId)
    {
        if (!string.IsNullOrEmpty(unidadId))
        {
            _navegacion.NavegarA(PageKey.DetalleUnidad, unidadId);
        }
    }

    private async Task GuardarAsync(UnidadProductiva unidad)
    {
        var guardada = await _territorio.GuardarUnidadAsync(unidad);
        _notificador.Mostrar("Unidad productiva guardada correctamente.");
        _navegacion.NavegarA(PageKey.DetalleUnidad, guardada.Id);
    }
}

/// <summary>Tarjeta de una unidad productiva.</summary>
public sealed record UnidadTarjeta(
    string Id,
    string Nombre,
    string Responsable,
    string Descripcion,
    EstiloInsignia Estado,
    string Lotes,
    string Cultivos,
    string Area)
{
    public static UnidadTarjeta Desde(UnidadProductiva u) => new(
        u.Id,
        u.Nombre,
        $"Responsable: {(string.IsNullOrWhiteSpace(u.Responsable) ? "Sin asignar" : u.Responsable)}",
        u.Descripcion,
        EstilosTerritorio.Unidad(u.Estado),
        $"{u.LotesRegistrados} lotes · {u.SublotesRegistrados} sublotes",
        $"{u.CultivosActivos} cultivos activos",
        $"{FormatoCo.Numero(u.AreaHa, 2, 3)} ha");
}

/// <summary>Colores de estado del módulo (ESTADO_CONFIG, ESTADOS_CULTIVO y StatusBadge del prototipo).</summary>
public static class EstilosTerritorio
{
    public static EstiloInsignia Unidad(EstadoUnidad estado) => estado switch
    {
        EstadoUnidad.Activa => new("Activa", "#DCFCE7", "#15803D"),
        EstadoUnidad.EnSeguimiento => new("En seguimiento", "#FEF3C7", "#92400E"),
        EstadoUnidad.EnRiesgo => new("En riesgo", "#FEE2E2", "#DC2626"),
        _ => new("Inactiva", "#F1F5F9", "#64748B"),
    };

    public static EstiloInsignia Area(EstadoArea estado) => estado == EstadoArea.Activo
        ? new("Activo", "#DCFCE7", "#15803D")
        : new("Inactivo", "#F1F5F9", "#64748B");

    public static EstiloInsignia Cultivo(EstadoCultivo estado) => estado switch
    {
        EstadoCultivo.Activo => new("Activo", "#DCFCE7", "#15803D"),
        EstadoCultivo.EnDesarrollo => new("En desarrollo", "#DBEAFE", "#1D4ED8"),
        EstadoCultivo.Finalizado => new("Finalizado", "#F1F5F9", "#64748B"),
        _ => new("Cancelado", "#FEE2E2", "#DC2626"),
    };

    /// <summary>StatusBadge de la rotación: verde si sigue en curso, gris si terminó (finalizado o cancelado).</summary>
    public static EstiloInsignia CultivoRotacion(EstadoCultivo estado)
    {
        var texto = Cultivo(estado).Texto;
        return estado is EstadoCultivo.Finalizado or EstadoCultivo.Cancelado
            ? new(texto, "#F1F5F9", "#64748B")
            : new(texto, "#DCFCE7", "#15803D");
    }
}
