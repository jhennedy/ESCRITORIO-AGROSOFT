using Agrosoft.Core.Auth;
using Agrosoft.Core.Common;
using Agrosoft.Core.Preferences;
using Agrosoft.Desktop.Modules.Auth.Services;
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
    private readonly IReconocedorBiometrico? _biometria;
    private readonly IAccesosBiometricos? _accesosBiometricos;
    private readonly IEnrolamientoBiometrico? _enrolamiento;
    private readonly IPlantillasBiometricas? _plantillas;

    /// <summary>Persona reconocida sin acceso guardado: se activa al iniciar sesión con correo y contraseña.</summary>
    private string? _personaPorActivar;

    public LoginViewModel(
        IAuthService authService, IPreferenciasService preferencias, ILogger<LoginViewModel> logger,
        IRegistroCuentasService? registroCuentas = null, TimeProvider? reloj = null, Shared.Services.ISelectorArchivos? selector = null,
        Func<string, string>? codificarFoto = null, IRecuperacionContrasenaService? recuperacion = null,
        IReconocedorBiometrico? biometria = null, IAccesosBiometricos? accesosBiometricos = null,
        IEnrolamientoBiometrico? enrolamiento = null, IPlantillasBiometricas? plantillas = null)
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
        _biometria = biometria;
        _accesosBiometricos = accesosBiometricos;
        _enrolamiento = enrolamiento;
        _plantillas = plantillas;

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
    [NotifyCanExecuteChangedFor(nameof(IngresarConBiometriaCommand))]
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
            var credenciales = new CredencialesLogin(correo, Contrasena);
            var resultado = await _authService.IniciarSesionAsync(credenciales, cancellationToken);

            if (!resultado.EsExitoso)
            {
                MensajeError = resultado.Error?.Mensaje ?? ErroresAutenticacion.Desconocido.Mensaje;
                return;
            }

            ActivarIngresoBiometrico(credenciales);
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

    /// <summary>Muestra los botones Rostro · Voz · Postura (solo si hay reconocedor biométrico).</summary>
    public bool BiometriaDisponible => _biometria is not null;

    /// <summary>
    /// Ingreso biométrico. El modelo solo identifica a la persona; la sesión la abre la API con las credenciales
    /// guardadas en este equipo. Si no hay credenciales guardadas, se activan con el siguiente inicio de sesión normal.
    /// </summary>
    [RelayCommand(CanExecute = nameof(PuedeIniciarSesion))]
    private async Task IngresarConBiometriaAsync(string? modo, CancellationToken cancellationToken)
    {
        if (_biometria is null || !Enum.TryParse<ModoBiometrico>(modo, ignoreCase: true, out var modoBiometrico))
        {
            return;
        }

        MensajeError = null;
        MensajeInformativo = null;
        try
        {
            var persona = await _biometria.ReconocerAsync(modoBiometrico);
            if (persona is null)
            {
                return; // canceló la ventana
            }

            var credenciales = _accesosBiometricos?.Obtener(persona);
            if (credenciales is null)
            {
                _personaPorActivar = persona;
                MensajeInformativo = $"Reconocido: {persona}. Es la primera vez en este equipo: inicia sesión con tu correo y "
                    + "contraseña para activar el ingreso biométrico.";
                return;
            }

            EstaCargando = true;
            var resultado = await _authService.IniciarSesionAsync(credenciales, cancellationToken);
            if (!resultado.EsExitoso)
            {
                if (resultado.Error == ErroresAutenticacion.CredencialesInvalidas)
                {
                    // La contraseña cambió: el acceso guardado ya no sirve.
                    _accesosBiometricos!.Eliminar(persona);
                    _personaPorActivar = persona;
                    MensajeError = $"Reconocido: {persona}, pero tu contraseña cambió. Inicia sesión con tu correo y "
                        + "contraseña para volver a activar el ingreso biométrico.";
                }
                else
                {
                    MensajeError = resultado.Error?.Mensaje ?? ErroresAutenticacion.Desconocido.Mensaje;
                }
            }
        }
        catch (OperationCanceledException)
        {
            // La ventana se cerró durante el inicio de sesión.
        }
        catch (Exception ex)
        {
            LogErrorInesperado(_logger, ex);
            MensajeError = "No se pudo usar el reconocimiento biométrico.";
        }
        finally
        {
            EstaCargando = false;
        }
    }

    /// <summary>Tras un inicio de sesión normal, guarda el acceso de la persona reconocida antes (si la hay).</summary>
    private void ActivarIngresoBiometrico(CredencialesLogin credenciales)
    {
        if (_personaPorActivar is null || _accesosBiometricos is null)
        {
            return;
        }

        try
        {
            _accesosBiometricos.Guardar(_personaPorActivar, credenciales);
        }
        catch (Exception ex)
        {
            LogErrorInesperado(_logger, ex); // no impide entrar: solo queda sin ingreso biométrico
        }
        finally
        {
            _personaPorActivar = null;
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
