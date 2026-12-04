using Agrosoft.Core.Auth;
using Agrosoft.Core.Common;
using Agrosoft.Core.Preferences;
using Agrosoft.Desktop.Shared.ViewModels;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;

namespace Agrosoft.Desktop.Modules.Auth.ViewModels;

/// <summary>
/// Pantalla de acceso (Login.tsx): inicio de sesión; registro, verificación del correo y recuperación de contraseña
/// están en LoginViewModel.Acceso.cs.
/// Solo conoce <see cref="IAuthService"/>: funciona igual con la autenticación simulada o con la API.
/// </summary>
public sealed partial class LoginViewModel : ViewModelBase
{
    private readonly IAuthService _authService;
    private readonly IPreferenciasService _preferencias;
    private readonly ILogger<LoginViewModel> _logger;

    public LoginViewModel(
        IAuthService authService, IPreferenciasService preferencias, ILogger<LoginViewModel> logger,
        IRegistroCuentasService? registroCuentas = null, TimeProvider? reloj = null, Shared.Services.ISelectorArchivos? selector = null,
        Func<string, string>? codificarFoto = null, IRecuperacionContrasenaService? recuperacion = null)
    {
        ArgumentNullException.ThrowIfNull(authService);
        ArgumentNullException.ThrowIfNull(preferencias);
        _authService = authService;
        _preferencias = preferencias;
        _logger = logger;
        _registroCuentas = registroCuentas;
        _reloj = reloj ?? TimeProvider.System;
        _selector = selector;
        _codificarFoto = codificarFoto ?? Shared.Services.FotoPerfilCodificador.ADataUrl;
        _recuperacion = recuperacion;

        var correoRecordado = preferencias.ObtenerCorreoRecordado();
        Correo = correoRecordado ?? string.Empty;
        Contrasena = string.Empty;
        Recordarme = correoRecordado is not null;
    }

    /// <summary>Muestra el aviso de que la autenticación activa es simulada (solo desarrollo).</summary>
    public bool EsAutenticacionSimulada => _authService.EsSimulado;

    [ObservableProperty]
    public partial string Correo { get; set; }

    [ObservableProperty]
    public partial string Contrasena { get; set; }

    [ObservableProperty]
    public partial bool MostrarContrasena { get; set; }

    [ObservableProperty]
    public partial bool Recordarme { get; set; }

    [ObservableProperty]
    public partial string? MensajeError { get; set; }

    [ObservableProperty]
    public partial string? MensajeInformativo { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(IniciarSesionCommand))]
    public partial bool EstaCargando { get; set; }

    partial void OnCorreoChanged(string value)
    {
        MensajeError = null;
    }

    partial void OnContrasenaChanged(string value) => MensajeError = null;

    private bool PuedeIniciarSesion() => !EstaCargando;

    [RelayCommand(CanExecute = nameof(PuedeIniciarSesion))]
    private async Task IniciarSesionAsync(CancellationToken cancellationToken)
    {
        MensajeError = null;
        MensajeInformativo = null;

        var errorValidacion = LoginValidator.Validar(Correo, Contrasena);
        if (errorValidacion is not null)
        {
            MensajeError = errorValidacion;
            return;
        }

        EstaCargando = true;
        try
        {
            var correo = LoginValidator.NormalizarCorreo(Correo);
            var resultado = await _authService.IniciarSesionAsync(new CredencialesLogin(correo, Contrasena), cancellationToken);

            if (!resultado.EsExitoso)
            {
                MensajeError = resultado.Error?.Mensaje ?? ErroresAutenticacion.Desconocido.Mensaje;
                return;
            }

            _preferencias.GuardarCorreoRecordado(Recordarme ? correo : null);
            Contrasena = string.Empty;
        }
        catch (OperationCanceledException)
        {
            // La ventana se cerró durante el inicio de sesión: no hay nada que mostrar.
        }
        catch (Exception ex)
        {
            LogErrorInesperado(_logger, ex);
            MensajeError = ErroresAutenticacion.Desconocido.Mensaje;
        }
        finally
        {
            EstaCargando = false;
        }
    }

    [RelayCommand]
    private void AlternarMostrarContrasena() => MostrarContrasena = !MostrarContrasena;

    /// <summary>Registro y recuperación de contraseña quedan fuera de la fase 1.</summary>
    [RelayCommand]
    private void MostrarFuncionPendiente(string? funcion)
    {
        MensajeError = null;
        MensajeInformativo = $"{funcion ?? "Esta opción"} estará disponible en una próxima fase.";
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Error inesperado durante el inicio de sesión.")]
    private static partial void LogErrorInesperado(ILogger logger, Exception exception);
}
