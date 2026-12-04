using Agrosoft.Core.Auth;
using Agrosoft.Core.Users;
using Agrosoft.Desktop.Navigation.Models;
using Agrosoft.Desktop.Navigation.Services;
using Agrosoft.Desktop.Shared.Services;
using Agrosoft.Desktop.Shared.ViewModels;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Agrosoft.Desktop.Modules.General.ViewModels;

/// <summary>Fila con interruptor de la configuración (SettingRow + Toggle).</summary>
public sealed partial class OpcionInterruptor(string etiqueta, string detalle, bool activa) : ObservableObject
{
    public string Etiqueta { get; } = etiqueta;

    public string Detalle { get; } = detalle;

    [ObservableProperty]
    public partial bool Activa { get; set; } = activa;
}

/// <summary>
/// Configuración (Configuracion.tsx): preferencias del sistema, notificaciones con interruptores y, solo para el
/// administrador, la configuración del sistema. Los botones Guardar muestran el aviso del prototipo; los valores
/// quedan en memoria hasta que el backend exponga las preferencias.
/// </summary>
public sealed partial class ConfiguracionViewModel : PageViewModel
{
    private readonly INotificador _notificador;

    public ConfiguracionViewModel(ISessionService sesion, INotificador notificador)
        : base(PageCatalog.Obtener(PageKey.Configuracion))
    {
        ArgumentNullException.ThrowIfNull(sesion);
        _notificador = notificador;
        MostrarSistema = sesion.SesionActual?.Usuario.Rol == Rol.Administrador;
    }

    public IReadOnlyList<string> Idiomas { get; } = ["Español (Colombia)", "English"];

    public IReadOnlyList<string> ZonasHorarias { get; } = ["América/Bogotá (UTC-5)"];

    public IReadOnlyList<string> FormatosFecha { get; } = ["DD/MM/YYYY", "MM/DD/YYYY", "YYYY-MM-DD"];

    [ObservableProperty]
    public partial string Idioma { get; set; } = "Español (Colombia)";

    [ObservableProperty]
    public partial string ZonaHoraria { get; set; } = "América/Bogotá (UTC-5)";

    [ObservableProperty]
    public partial string FormatoFecha { get; set; } = "DD/MM/YYYY";

    public IReadOnlyList<OpcionInterruptor> Notificaciones { get; } =
    [
        new("Incidencias activas", "Cuando se registre o actualice una incidencia", true),
        new("Tratamientos próximos a vencer", "Recordatorio 2 días antes del vencimiento", true),
        new("Inventario bajo", "Cuando un ítem baje del stock mínimo", true),
        new("Alertas de sensores", "Cuando una lectura esté fuera del rango", true),
        new("Recordatorios de tareas", "Notificación cuando venza una tarea asignada", false),
        new("Notificaciones por correo", "Recibir alertas críticas en el correo registrado", true),
    ];

    /// <summary>"Configuración del sistema": solo el administrador.</summary>
    public bool MostrarSistema { get; }

    public IReadOnlyList<OpcionInterruptor> Sistema { get; } =
    [
        new("Mantenimiento", "Activar modo de mantenimiento (usuarios no podrán ingresar)", false),
        new("Respaldo automático", "Copia de seguridad diaria a las 02:00 AM", true),
        new("Registros de auditoría", "Mantener historial de acciones de usuarios", true),
    ];

    [RelayCommand]
    private void GuardarPreferencias() => _notificador.Mostrar("Preferencias guardadas");

    [RelayCommand]
    private void GuardarNotificaciones() => _notificador.Mostrar("Configuración de notificaciones guardada");

    [RelayCommand]
    private void GuardarSistema() => _notificador.Mostrar("Configuración del sistema guardada");
}
