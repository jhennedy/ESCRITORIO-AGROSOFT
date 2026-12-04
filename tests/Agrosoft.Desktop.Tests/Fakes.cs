using Agrosoft.Core.Auth;
using Agrosoft.Core.Common;
using Agrosoft.Core.Preferences;
using Agrosoft.Core.Users;
using Agrosoft.Infrastructure.Session;

namespace Agrosoft.Desktop.Tests;

internal static class Sesiones
{
    public static SessionService Con(Rol rol)
    {
        var sesion = new SessionService();
        sesion.Iniciar(new SesionUsuario(
            new Usuario("1", "Carlos", "Mendoza", "admin@agrosoft.co", "", "", rol, EstadoUsuario.Activo),
            TokenAcceso: null, ExpiraEn: null, EsSimulada: true));
        return sesion;
    }
}

internal sealed class AuthServiceFalso(Result<SesionUsuario> resultado) : IAuthService
{
    public CredencialesLogin? UltimasCredenciales { get; private set; }

    public bool EsSimulado => true;

    public Task<Result<SesionUsuario>> IniciarSesionAsync(CredencialesLogin credenciales, CancellationToken cancellationToken = default)
    {
        UltimasCredenciales = credenciales;
        return Task.FromResult(resultado);
    }

    public Task CerrarSesionAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
}

internal sealed class PreferenciasFalsas(string? correoInicial = null) : IPreferenciasService
{
    public string? Correo { get; private set; } = correoInicial;

    public string? ObtenerCorreoRecordado() => Correo;

    public void GuardarCorreoRecordado(string? correo) => Correo = correo;
}

/// <summary>Navegación que solo registra la última página pedida (compartida por las pruebas de los módulos nuevos).</summary>
internal sealed class NavegacionRegistrada : Agrosoft.Desktop.Navigation.Services.INavigationService
{
    public event System.ComponentModel.PropertyChangedEventHandler? PropertyChanged;

    public event EventHandler? Navegado;

    public Agrosoft.Desktop.Navigation.Models.PageKey? Pagina { get; private set; }

    public object? Parametro { get; private set; }

    public int Retrocesos { get; private set; }

    public Agrosoft.Desktop.Navigation.Models.PageKey? PaginaActual => Pagina;

    public Agrosoft.Desktop.Shared.ViewModels.PageViewModel? VistaActual => null;

    public bool PuedeVolver => true;

    public void NavegarA(Agrosoft.Desktop.Navigation.Models.PageKey pagina, object? parametro = null)
    {
        (Pagina, Parametro) = (pagina, parametro);
        PropertyChanged?.Invoke(this, new System.ComponentModel.PropertyChangedEventArgs(nameof(PaginaActual)));
        Navegado?.Invoke(this, EventArgs.Empty);
    }

    public void Volver() => Retrocesos++;

    public void Reiniciar() => Pagina = null;
}
