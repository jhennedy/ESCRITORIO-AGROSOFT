using System.Collections.ObjectModel;
using System.IO;
using Agrosoft.Core.Auth;
using Agrosoft.Core.Common;
using Agrosoft.Desktop.Modules.Auth.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Agrosoft.Desktop.Modules.Auth.ViewModels;

/// <summary>Pantallas de acceso (Mode de Login.tsx).</summary>
public enum ModoAcceso
{
    Login,
    Registro,
    VerificarCorreo,
    Recuperar,
    RecuperacionEnviada,
    NuevaContrasena,
    ContrasenaActualizada,
}

/// <summary>Casilla del código de verificación de 6 caracteres.</summary>
public sealed partial class CaracterCodigo : ObservableObject
{
    public CaracterCodigo(int indice) => Indice = indice;

    public int Indice { get; }

    [ObservableProperty]
    public partial string Valor { get; set; } = string.Empty;
}

/// <summary>
/// Registro, verificación de correo y recuperación de contraseña de Login.tsx.
/// Registro: con la API (<see cref="IRegistroCuentasService.EsSimulado"/> = false) «Crear cuenta» crea la cuenta pendiente
/// y el servidor envía el código real; el servidor lo valida y aplica los intentos y el reenvío cada 60 s. Sin API es la
/// SIMULACIÓN del prototipo (código 123456, sin correos).
/// </summary>
public sealed partial class LoginViewModel
{
    public const string CodigoSimulado = "123456";
    private const int SegundosCodigo = 600;
    private const int MaximoIntentos = 5;

    private readonly IRegistroCuentasService? _registroCuentas;
    private readonly TimeProvider _reloj;
    private readonly Shared.Services.ISelectorArchivos? _selector;
    private readonly Func<string, string> _codificarFoto;
    private readonly IRecuperacionContrasenaService? _recuperacion;
    private DateTimeOffset _venceCodigo;
    private DateTimeOffset? _ultimoReenvio;
    private DateTimeOffset _venceEnlace;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(EsRegistro), nameof(EsLogin), nameof(MostrarPie), nameof(EsVerificar), nameof(EsRecuperar), nameof(EsEnviada),
        nameof(EsNueva), nameof(EsActualizada))]
    public partial ModoAcceso Modo { get; private set; }

    public bool EsLogin => Modo == ModoAcceso.Login;

    public bool EsVerificar => Modo == ModoAcceso.VerificarCorreo;

    public bool EsRecuperar => Modo == ModoAcceso.Recuperar;

    public bool EsEnviada => Modo == ModoAcceso.RecuperacionEnviada;

    public bool EsNueva => Modo == ModoAcceso.NuevaContrasena;

    public bool EsActualizada => Modo == ModoAcceso.ContrasenaActualizada;

    public bool EsRegistro => Modo == ModoAcceso.Registro;

    public bool MostrarPie => Modo != ModoAcceso.Registro;

    /// <summary>
    /// Recuperación del prototipo (enlace de prueba dentro del escritorio). Con la API el correo es real y trae un código:
    /// «Abrir enlace de recuperación de prueba» se cambia por «Ingresar el código» y se ocultan los avisos de simulación.
    /// </summary>
    public bool RecuperacionSimulada => _recuperacion?.EsSimulado ?? true;

    /// <summary>Registro del prototipo (código 123456). Con la API se ocultan los avisos de simulación.</summary>
    public bool RegistroSimulado => _registroCuentas?.EsSimulado ?? true;

    /// <summary>
    /// Aviso tras verificar el correo. Con la API el Aprendiz queda activo (cambio del 2026-12-04), pero el Encargado
    /// técnico queda por aprobar (RG3), así que a él no se le dice «Ya puedes iniciar sesión».
    /// </summary>
    public string TextoCorreoVerificado => RegistroSimulado || RegRol == "aprendiz"
        ? "Correo verificado. Ya puedes iniciar sesión con tu cuenta."
        : "Correo verificado. Un administrador revisará tu solicitud antes de activar el acceso.";

    /// <summary>"Correo verificado. Ya puedes iniciar sesión con tu cuenta."</summary>
    [ObservableProperty]
    public partial bool CorreoVerificado { get; private set; }

    // ── Registro ──
    public IReadOnlyList<KeyValuePair<string, string>> RolesSolicitables { get; } =
        [new("aprendiz", "Aprendiz"), new("productor", "Encargado técnico")];

    public IReadOnlyList<string> Programas { get; } = ["Análisis y desarrollo de software", "Agricultores"];

    [ObservableProperty]
    public partial string RegNombre { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string RegApellido { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CorreoEnmascarado))]
    public partial string RegCorreo { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string RegTelefono { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string RegIdentificacion { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TextoCorreoVerificado))]
    public partial string RegRol { get; set; } = "aprendiz";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SinPrograma))]
    public partial string? RegPrograma { get; set; }

    public bool SinPrograma => string.IsNullOrEmpty(RegPrograma);

    [ObservableProperty]
    public partial string RegFicha { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TieneFoto))]
    public partial string? RegFoto { get; set; }

    public bool TieneFoto => !string.IsNullOrEmpty(RegFoto);

    [ObservableProperty]
    public partial string RegContrasena { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string RegConfirmacion { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool RegMostrarContrasena { get; set; }

    [ObservableProperty]
    public partial string? RegError { get; private set; }

    partial void OnRegContrasenaChanged(string value) => RegError = null;

    partial void OnRegConfirmacionChanged(string value) => RegError = null;

    // ── Verificación ──
    public ObservableCollection<CaracterCodigo> Codigo { get; } = [.. Enumerable.Range(0, 6).Select(i => new CaracterCodigo(i))];

    public string CorreoEnmascarado
    {
        get
        {
            var dominio = RegCorreo.Contains('@', StringComparison.Ordinal) ? $"@{RegCorreo.Split('@')[^1]}" : RegCorreo[Math.Max(0, RegCorreo.Length - 4)..];
            return $"•••••••{dominio}";
        }
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CuentaRegresiva), nameof(CodigoVencido), nameof(CodigoSinIniciar), nameof(TextoVencimiento))]
    public partial int SegundosRestantes { get; private set; } = SegundosCodigo;

    public bool CodigoVencido => SegundosRestantes <= 0;

    public bool CodigoSinIniciar => SegundosRestantes == SegundosCodigo;

    /// <summary>"El código vence en 10 min", luego la cuenta regresiva y al final "El código venció".</summary>
    public string TextoVencimiento => CodigoVencido ? "El código venció" : CodigoSinIniciar ? $"El código vence en {CuentaRegresiva}" : CuentaRegresiva;

    public string CuentaRegresiva => SegundosRestantes == SegundosCodigo ? "10 min" : $"{SegundosRestantes / 60}:{SegundosRestantes % 60:00} min";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(VerificarCommand))]
    public partial bool CodigoCompleto { get; private set; }

    [ObservableProperty]
    public partial string? ErrorVerificacion { get; private set; }

    [ObservableProperty]
    public partial string? AvisoReenvio { get; private set; }

    [ObservableProperty]
    public partial string? ErrorReenvio { get; private set; }

    private int _intentosFallidos;

    // ── Recuperación ──
    [ObservableProperty]
    public partial string CorreoRecuperacion { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string? ErrorRecuperacion { get; private set; }

    [ObservableProperty]
    public partial string NuevaContrasena { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string ConfirmacionContrasena { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool MostrarNueva { get; set; }

    [ObservableProperty]
    public partial bool MostrarConfirmacion { get; set; }

    [ObservableProperty]
    public partial string? ErrorNuevaContrasena { get; private set; }

    partial void OnNuevaContrasenaChanged(string value) => ErrorNuevaContrasena = null;

    partial void OnConfirmacionContrasenaChanged(string value) => ErrorNuevaContrasena = null;

    [RelayCommand]
    private void IrARegistro()
    {
        MensajeInformativo = null;
        MensajeError = null;
        Modo = ModoAcceso.Registro;
    }

    [RelayCommand]
    private void IrARecuperar()
    {
        MensajeInformativo = null;
        MensajeError = null;
        ErrorRecuperacion = null;
        Modo = ModoAcceso.Recuperar;
    }

    /// <summary>returnFromReset y los botones "Volver al inicio de sesión".</summary>
    [RelayCommand]
    private void VolverALogin()
    {
        Contrasena = string.Empty;
        MensajeError = null;
        Modo = ModoAcceso.Login;
    }

    [RelayCommand]
    private void VolverARegistro()
    {
        ErrorVerificacion = null;
        Modo = ModoAcceso.Registro;
    }

    [RelayCommand]
    private void QuitarFoto() => RegFoto = null;

    /// <summary>"Sube una foto de perfil opcional".</summary>
    [RelayCommand]
    private void ElegirFoto()
    {
        if (_selector?.SeleccionarImagen() is { } ruta)
        {
            RegFoto = ruta;
        }
    }

    [RelayCommand]
    private void AlternarRegMostrar() => RegMostrarContrasena = !RegMostrarContrasena;

    [RelayCommand]
    private void AlternarMostrarNueva() => MostrarNueva = !MostrarNueva;

    [RelayCommand]
    private void AlternarMostrarConfirmacion() => MostrarConfirmacion = !MostrarConfirmacion;

    /// <summary>handleRegister: valida y abre la verificación del correo con un código nuevo de 10 minutos.</summary>
    [RelayCommand]
    private async Task CrearCuentaAsync()
    {
        RegError = RegistroValidator.ValidarRegistro(RegNombre, RegApellido, RegCorreo, RegTelefono, RegIdentificacion, RegContrasena, RegConfirmacion);
        if (RegError is not null)
        {
            return;
        }

        EstaCargando = true;
        try
        {
            if (RegistroSimulado)
            {
                await Task.Delay(TimeSpan.FromMilliseconds(800), _reloj).ConfigureAwait(true);
            }
            else
            {
                await _registroCuentas!.SolicitarCodigoAsync(CrearSolicitud(CodificarFotoRegistro()), RegContrasena).ConfigureAwait(true);
            }
        }
        catch (ServicioDatosException ex)
        {
            RegError = MensajeRegistro(ex.Message);
            return;
        }
        catch (Exception ex) when (ex is IOException or NotSupportedException or UriFormatException or ArgumentException
                                       or InvalidOperationException or System.Runtime.InteropServices.COMException)
        {
            RegError = "No se pudo leer la foto. Elige otra imagen JPG o PNG.";
            return;
        }
        finally
        {
            EstaCargando = false;
        }

        ReiniciarCodigo();
        _ultimoReenvio = null;
        AvisoReenvio = null;
        ErrorReenvio = null;
        CorreoVerificado = false;
        Modo = ModoAcceso.VerificarCorreo;
    }

    /// <summary>handleCodeChange: reparte lo escrito o pegado desde la casilla indicada. Devuelve la casilla que recibe el foco.</summary>
    public int EscribirCodigo(int indice, string? texto)
    {
        var caracteres = new string((texto ?? string.Empty).Where(char.IsAsciiLetterOrDigit).Select(char.ToUpperInvariant).ToArray());
        caracteres = caracteres[..Math.Min(caracteres.Length, 6 - indice)];
        if (caracteres.Length == 0)
        {
            Codigo[indice].Valor = string.Empty;
        }
        else
        {
            for (var i = 0; i < caracteres.Length; i++)
            {
                Codigo[indice + i].Valor = caracteres[i].ToString();
            }
        }

        ErrorVerificacion = null;
        if (EsNueva)
        {
            ErrorNuevaContrasena = null;
        }

        CodigoCompleto = Codigo.All(c => c.Valor.Length == 1);
        return caracteres.Length == 0 ? indice : Math.Min(5, indice + caracteres.Length);
    }

    /// <summary>Actualiza el contador del código (lo llama un temporizador de la vista cada segundo).</summary>
    public void ActualizarCuentaRegresiva() =>
        SegundosRestantes = Math.Max(0, (int)Math.Ceiling((_venceCodigo - _reloj.GetUtcNow()).TotalSeconds));

    private bool PuedeVerificar() => CodigoCompleto && !EstaCargando;

    /// <summary>verifyEmail: código vigente, máximo 5 intentos y código 123456; luego registra la solicitud.</summary>
    [RelayCommand(CanExecute = nameof(PuedeVerificar))]
    private async Task VerificarAsync()
    {
        if (!RegistroSimulado)
        {
            await VerificarEnServidorAsync().ConfigureAwait(true);
            return;
        }

        if (_reloj.GetUtcNow() >= _venceCodigo)
        {
            SegundosRestantes = 0;
            ErrorVerificacion = "El código no es válido o ya venció. Solicita uno nuevo.";
            return;
        }

        if (_intentosFallidos >= MaximoIntentos)
        {
            ErrorVerificacion = "Demasiados intentos fallidos. Solicita un código nuevo.";
            return;
        }

        if (string.Concat(Codigo.Select(c => c.Valor)) != CodigoSimulado)
        {
            _intentosFallidos++;
            ErrorVerificacion = $"Código incorrecto. Te quedan {MaximoIntentos - _intentosFallidos} intento(s)."
                + (_intentosFallidos == MaximoIntentos ? " Demasiados intentos fallidos. Solicita un código nuevo." : string.Empty);
            return;
        }

        EstaCargando = true;
        VerificarCommand.NotifyCanExecuteChanged();
        try
        {
            var correo = RegCorreo.Trim().ToLowerInvariant();
            var registrado = _registroCuentas is null || await _registroCuentas.RegistrarAsync(new SolicitudRegistro(
                RegNombre.Trim(), RegApellido.Trim(), correo, RegTelefono, RegIdentificacion, RegRol,
                string.IsNullOrWhiteSpace(RegPrograma) ? null : RegPrograma.Trim(), string.IsNullOrWhiteSpace(RegFicha) ? null : RegFicha.Trim(), RegFoto));
            if (!registrado)
            {
                ErrorVerificacion = "Este correo ya está registrado. Intenta iniciar sesión.";
                return;
            }

            CompletarVerificacion(correo);
            await RegistrarBiometriaAsync(correo, RegContrasena, $"{RegNombre.Trim()} {RegApellido.Trim()}".Trim()).ConfigureAwait(true);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            ErrorVerificacion = "No se pudo completar el registro. Intenta de nuevo.";
        }
        finally
        {
            EstaCargando = false;
            VerificarCommand.NotifyCanExecuteChanged();
        }
    }

    /// <summary>resendCode: un código nuevo como máximo cada 60 segundos.</summary>
    [RelayCommand]
    private async Task ReenviarCodigoAsync()
    {
        if (!RegistroSimulado)
        {
            try
            {
                await _registroCuentas!.ReenviarCodigoAsync(RegCorreo).ConfigureAwait(true);
            }
            catch (ServicioDatosException ex)
            {
                AvisoReenvio = null;
                ErrorReenvio = ex.Message;
                return;
            }

            ReiniciarCodigo();
            ErrorReenvio = null;
            AvisoReenvio = "Te enviamos un código nuevo. Revisa también la carpeta de spam.";
            return;
        }

        var ahora = _reloj.GetUtcNow();
        if (_ultimoReenvio is { } ultimo && ahora - ultimo < TimeSpan.FromSeconds(60))
        {
            AvisoReenvio = null;
            ErrorReenvio = "Espera 60 segundos antes de pedir otro código.";
            return;
        }

        _ultimoReenvio = ahora;
        ReiniciarCodigo();
        ErrorReenvio = null;
        AvisoReenvio = "Te enviamos un código nuevo. Revisa también la carpeta de spam.";
    }

    /// <summary>
    /// "Enviar enlace". Simulado: genera un enlace de prueba válido por 10 minutos. Con la API el servidor envía el
    /// correo real (responde igual exista o no la cuenta) y se muestra «¡Correo enviado!».
    /// </summary>
    [RelayCommand]
    private async Task EnviarEnlaceAsync()
    {
        if (EstaCargando)
        {
            return;
        }

        // Solo se valida el correo (la contraseña de relleno nunca genera error).
        ErrorRecuperacion = LoginValidator.Validar(CorreoRecuperacion, "-");
        if (ErrorRecuperacion is not null)
        {
            return;
        }

        if (!RecuperacionSimulada)
        {
            EstaCargando = true;
            try
            {
                await _recuperacion!.SolicitarEnlaceAsync(CorreoRecuperacion).ConfigureAwait(true);
            }
            catch (ServicioDatosException ex)
            {
                ErrorRecuperacion = ex.Message;
                return;
            }
            finally
            {
                EstaCargando = false;
            }

            Modo = ModoAcceso.RecuperacionEnviada;
            return;
        }

        _venceEnlace = _reloj.GetUtcNow().AddMinutes(10);
        Modo = ModoAcceso.RecuperacionEnviada;
    }

    /// <summary>"Abrir enlace de recuperación de prueba".</summary>
    [RelayCommand]
    private void AbrirEnlace()
    {
        NuevaContrasena = string.Empty;
        ConfirmacionContrasena = string.Empty;
        ErrorNuevaContrasena = _reloj.GetUtcNow() < _venceEnlace ? null : "El enlace no es válido o ya venció. Solicita uno nuevo.";
        Modo = ModoAcceso.NuevaContrasena;
    }

    /// <summary>«Ingresar el código» (solo con la API): pantalla «Nueva contraseña» con las casillas del código del correo.</summary>
    [RelayCommand]
    private void IngresarCodigo()
    {
        ReiniciarCodigo();
        NuevaContrasena = string.Empty;
        ConfirmacionContrasena = string.Empty;
        ErrorNuevaContrasena = null;
        Modo = ModoAcceso.NuevaContrasena;
    }

    /// <summary>saveNewPassword: enlace vigente y reglas de contraseña. Con la API, el servidor comprueba el código.</summary>
    [RelayCommand]
    private async Task RestablecerAsync()
    {
        if (EstaCargando)
        {
            return;
        }

        if (!RecuperacionSimulada)
        {
            await RestablecerEnServidorAsync().ConfigureAwait(true);
            return;
        }

        if (_reloj.GetUtcNow() >= _venceEnlace)
        {
            ErrorNuevaContrasena = "El enlace no es válido o ya venció. Solicita uno nuevo.";
            return;
        }

        ErrorNuevaContrasena = RegistroValidator.ValidarContrasena(NuevaContrasena, ConfirmacionContrasena);
        if (ErrorNuevaContrasena is not null)
        {
            return;
        }

        EstaCargando = true;
        try
        {
            await Task.Delay(TimeSpan.FromMilliseconds(650), _reloj).ConfigureAwait(true);
            _venceEnlace = DateTimeOffset.MinValue;
            NuevaContrasena = string.Empty;
            ConfirmacionContrasena = string.Empty;
            Modo = ModoAcceso.ContrasenaActualizada;
        }
        finally
        {
            EstaCargando = false;
        }
    }

    /// <summary>Código completo y reglas de contraseña; el servidor comprueba el código, su vencimiento y los intentos.</summary>
    private async Task RestablecerEnServidorAsync()
    {
        if (!CodigoCompleto)
        {
            ErrorNuevaContrasena = MensajeCodigoIncompleto;
            return;
        }

        ErrorNuevaContrasena = RegistroValidator.ValidarContrasena(NuevaContrasena, ConfirmacionContrasena);
        if (ErrorNuevaContrasena is not null)
        {
            return;
        }

        EstaCargando = true;
        try
        {
            await _recuperacion!.RestablecerConCodigoAsync(CorreoRecuperacion, string.Concat(Codigo.Select(c => c.Valor)), NuevaContrasena)
                .ConfigureAwait(true);
            NuevaContrasena = string.Empty;
            ConfirmacionContrasena = string.Empty;
            Modo = ModoAcceso.ContrasenaActualizada;
        }
        catch (ServicioDatosException ex)
        {
            ErrorNuevaContrasena = ex.Message;
        }
        finally
        {
            EstaCargando = false;
        }
    }

    public const string MensajeCodigoIncompleto = "Escribe los 6 caracteres del código que llegó a tu correo.";

    /// <summary>El servidor comprueba el código, los intentos y el vencimiento; sus mensajes son los del prototipo.</summary>
    private async Task VerificarEnServidorAsync()
    {
        EstaCargando = true;
        VerificarCommand.NotifyCanExecuteChanged();
        try
        {
            var correo = RegCorreo.Trim().ToLowerInvariant();
            await _registroCuentas!.VerificarCodigoAsync(correo, string.Concat(Codigo.Select(c => c.Valor))).ConfigureAwait(true);
            CompletarVerificacion(correo);
            await RegistrarBiometriaAsync(correo, RegContrasena, $"{RegNombre.Trim()} {RegApellido.Trim()}".Trim()).ConfigureAwait(true);
        }
        catch (ServicioDatosException ex)
        {
            ErrorVerificacion = ex.Message;
        }
        finally
        {
            EstaCargando = false;
            VerificarCommand.NotifyCanExecuteChanged();
        }
    }

    private void CompletarVerificacion(string correo)
    {
        Correo = correo;
        Contrasena = string.Empty;
        MensajeError = null;
        CorreoVerificado = true;
        Modo = ModoAcceso.Login;
    }

    /// <summary>
    /// Tras verificar el correo, la persona nueva registra ahí mismo su rostro, su postura y su voz (cada paso se puede
    /// omitir con «Cancelar»). Las muestras quedan en este equipo y el acceso se enlaza con su correo y contraseña,
    /// igual que el de los 5 integrantes del modelo de Teachable Machine, que no se tocan.
    /// </summary>
    private async Task RegistrarBiometriaAsync(string correo, string contrasena, string nombre)
    {
        if (_enrolamiento is null || _plantillas is null || _accesosBiometricos is null || string.IsNullOrEmpty(contrasena))
        {
            return;
        }

        try
        {
            ModoBiometrico[] pasos = [ModoBiometrico.Rostro, ModoBiometrico.Postura, ModoBiometrico.Voz];
            var guardados = new List<string>();
            for (var i = 0; i < pasos.Length; i++)
            {
                var modo = pasos[i];
                var titulo = $"Registro {i + 1} de {pasos.Length}: {modo.ToString().ToLowerInvariant()}";
                var muestras = await _enrolamiento.CapturarAsync(modo, titulo).ConfigureAwait(true);
                if (muestras is { Length: > 0 })
                {
                    _plantillas.Guardar(correo, nombre, modo, muestras);
                    guardados.Add(modo.ToString().ToLowerInvariant());
                }
            }

            if (guardados.Count > 0)
            {
                _accesosBiometricos.Guardar(correo, new CredencialesLogin(correo, contrasena));
                MensajeInformativo = $"Ingreso biométrico activado ({string.Join(", ", guardados)}). "
                    + "Ya puedes entrar con los botones Rostro, Voz o Postura.";
            }
        }
        catch (Exception ex)
        {
            LogErrorInesperado(_logger, ex); // el registro de la cuenta ya terminó: solo queda sin biometría
        }
    }

    private SolicitudRegistro CrearSolicitud(string? foto) => new(
        RegNombre.Trim(), RegApellido.Trim(), RegCorreo.Trim().ToLowerInvariant(), RegTelefono, RegIdentificacion, RegRol,
        string.IsNullOrWhiteSpace(RegPrograma) ? null : RegPrograma.Trim(), string.IsNullOrWhiteSpace(RegFicha) ? null : RegFicha.Trim(), foto);

    /// <summary>La API guarda la foto como data URL (máx. ~1 MB): se reduce a 512 px en JPEG.</summary>
    private string? CodificarFotoRegistro() => string.IsNullOrEmpty(RegFoto) ? null : _codificarFoto(RegFoto);

    /// <summary>El correo ya registrado se informa con el texto del prototipo.</summary>
    internal static string MensajeRegistro(string mensajeServidor) =>
        mensajeServidor.Contains("Ya existe un usuario con ese correo", StringComparison.OrdinalIgnoreCase)
            ? "Este correo ya está registrado. Intenta iniciar sesión."
            : mensajeServidor;

    private void ReiniciarCodigo()
    {
        foreach (var caracter in Codigo)
        {
            caracter.Valor = string.Empty;
        }

        CodigoCompleto = false;
        ErrorVerificacion = null;
        _intentosFallidos = 0;
        _venceCodigo = _reloj.GetUtcNow().AddSeconds(SegundosCodigo);
        SegundosRestantes = SegundosCodigo;
    }
}
