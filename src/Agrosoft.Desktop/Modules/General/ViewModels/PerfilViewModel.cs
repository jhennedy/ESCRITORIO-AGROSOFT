using System.IO;
using System.Text.RegularExpressions;
using Agrosoft.Core.Auth;
using Agrosoft.Core.Common;
using Agrosoft.Core.Users;
using Agrosoft.Desktop.Navigation.Models;
using Agrosoft.Desktop.Navigation.Services;
using Agrosoft.Desktop.Shared.Services;
using Agrosoft.Desktop.Shared.ViewModels;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Agrosoft.Desktop.Modules.General.ViewModels;

/// <summary>
/// Mi Perfil (Perfil.tsx): tarjeta de identidad con foto, datos de la cuenta no editables, datos personales con
/// validación y barra Descartar / Guardar cambios, Seguridad con el cambio de contraseña y,
/// fuera del prototipo (autorizado), la tarjeta «Telegram» para vincular la cuenta con el bot.
/// Al salir con cambios sin guardar pide confirmación ("Tienes cambios sin guardar").
/// Guarda con <see cref="IPerfilService"/> (API: PATCH /usuarios/:id y PATCH /usuarios/me/password). Si el servidor
/// rechaza algo, el mensaje se muestra debajo del campo afectado; sin servicio (pruebas antiguas) se simula como el prototipo.
/// </summary>
public sealed partial class PerfilViewModel : PageViewModel, IProtegeSalida
{
    /// <summary>Retardo simulado del guardado (800 ms en el prototipo).</summary>
    public static TimeSpan RetardoGuardado { get; set; } = TimeSpan.FromMilliseconds(800);

    private const long TamanoMaximoFoto = 2 * 1024 * 1024;

    private readonly ISessionService _sesion;
    private readonly INotificador _notificador;
    private readonly IDialogService _dialogos;
    private readonly ISelectorArchivos _archivos;
    private readonly IPerfilService? _perfil;
    private readonly Func<string, string> _codificarFoto;
    private DatosPerfil _guardado;

    public PerfilViewModel(
        ISessionService sesion,
        INotificador notificador,
        IDialogService dialogos,
        ISelectorArchivos archivos,
        IPerfilService? perfil = null,
        Func<string, string>? codificarFoto = null,
        ITelegramVinculoService? telegram = null,
        INavegadorExterno? navegador = null)
        : base(PageCatalog.Obtener(PageKey.Perfil))
    {
        _sesion = sesion;
        _notificador = notificador;
        _dialogos = dialogos;
        _archivos = archivos;
        _perfil = perfil;
        _codificarFoto = codificarFoto ?? FotoPerfilCodificador.ADataUrl;
        Telegram = telegram is null ? null : new TelegramVinculoViewModel(telegram, notificador, navegador);
        var usuario = sesion.SesionActual?.Usuario;
        Foto = usuario?.Foto;
        Identificacion = usuario?.Identificacion ?? string.Empty;
        RolVisible = usuario?.Rol.ANombreVisible() ?? string.Empty;
        _guardado = new DatosPerfil(usuario?.Nombre ?? string.Empty, usuario?.Apellido ?? string.Empty, usuario?.Correo ?? string.Empty, usuario?.Telefono ?? string.Empty);
        Restablecer();
    }

    /// <summary>Tarjeta «Telegram» (fuera del prototipo, autorizada); null sin servicio (pruebas antiguas).</summary>
    public TelegramVinculoViewModel? Telegram { get; }

    /// <summary>Solo consulta el vínculo con Telegram; un fallo ahí se muestra en su tarjeta, no en toda la página.</summary>
    public override Task CargarAsync(CancellationToken cancellationToken = default) =>
        Telegram?.CargarAsync(cancellationToken) ?? Task.CompletedTask;

    private sealed record DatosPerfil(string Nombre, string Apellido, string Correo, string Telefono);

    public string Identificacion { get; }

    public string RolVisible { get; }

    public string NombreGuardado => $"{_guardado.Nombre} {_guardado.Apellido}".Trim();

    public string CorreoGuardado => _guardado.Correo;

    public string Iniciales => $"{Inicial(_guardado.Nombre)}{Inicial(_guardado.Apellido)}";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TieneFoto))]
    public partial string? Foto { get; private set; }

    public bool TieneFoto => Foto is not null;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Errores), nameof(PuedeGuardar), nameof(TieneCambiosSinGuardar))]
    public partial string Nombre { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Errores), nameof(PuedeGuardar), nameof(TieneCambiosSinGuardar))]
    public partial string Apellido { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Errores), nameof(PuedeGuardar), nameof(TieneCambiosSinGuardar))]
    public partial string Correo { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Errores), nameof(PuedeGuardar), nameof(TieneCambiosSinGuardar))]
    public partial string Telefono { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Errores), nameof(TieneCambiosSinGuardar))]
    public partial bool Editando { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PuedeGuardar))]
    public partial bool Guardando { get; private set; }

    /// <summary>Errores visibles solo mientras se edita.</summary>
    public ErroresPerfil Errores => Editando ? ConErrorDelServidor(Validar()) : ErroresPerfil.Ninguno;

    /// <summary>Rechazo del correo por el servidor (p. ej. «Solo el administrador puede cambiar el correo.»).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Errores))]
    public partial string? ErrorCorreoServidor { get; private set; }

    /// <summary>Error del servidor que no corresponde a un campo (sin conexión, sesión vencida…).</summary>
    [ObservableProperty]
    public partial string? ErrorGuardado { get; private set; }

    partial void OnCorreoChanged(string value) => ErrorCorreoServidor = null;

    public bool TieneCambiosSinGuardar => Editando && Actual != _guardado;

    public bool PuedeGuardar => TieneCambiosSinGuardar && !Validar().HayErrores && !Guardando;

    // ── Seguridad ──
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TextoBotonSeguridad))]
    public partial bool SeguridadAbierta { get; private set; }

    public string TextoBotonSeguridad => SeguridadAbierta ? "Cerrar" : "Cambiar contraseña";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PuedeActualizarContrasena))]
    public partial string ContrasenaActual { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PuedeActualizarContrasena), nameof(ErrorConfirmacion))]
    public partial string ContrasenaNueva { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PuedeActualizarContrasena), nameof(ErrorConfirmacion))]
    public partial string ContrasenaConfirmacion { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PuedeActualizarContrasena))]
    public partial bool ActualizandoContrasena { get; private set; }

    [ObservableProperty]
    public partial string? ErrorContrasenaActual { get; private set; }

    [ObservableProperty]
    public partial string? ErrorContrasenaNueva { get; private set; }

    /// <summary>Error del servidor al cambiar la contraseña que no corresponde a un campo.</summary>
    [ObservableProperty]
    public partial string? ErrorContrasena { get; private set; }

    partial void OnContrasenaActualChanged(string value) => ErrorContrasenaActual = null;

    partial void OnContrasenaNuevaChanged(string value) => ErrorContrasenaNueva = null;

    public string? ErrorConfirmacion =>
        ContrasenaConfirmacion.Length > 0 && ContrasenaConfirmacion != ContrasenaNueva ? "Las contraseñas no coinciden." : null;

    public bool PuedeActualizarContrasena =>
        ContrasenaActual.Length > 0 && ContrasenaNueva.Length > 0 && ContrasenaConfirmacion == ContrasenaNueva && !ActualizandoContrasena;

    private DatosPerfil Actual => new(Nombre, Apellido, Correo, Telefono);

    [RelayCommand]
    private void Editar() => Editando = true;

    [RelayCommand]
    private void Descartar()
    {
        Restablecer();
        LimpiarErroresServidor();
        Editando = false;
    }

    [RelayCommand]
    private async Task GuardarAsync()
    {
        if (!PuedeGuardar)
        {
            return;
        }

        Guardando = true;
        LimpiarErroresServidor();
        var nuevo = new DatosPerfil(Nombre.Trim(), Apellido.Trim(), Correo.Trim(), Telefono.Trim());
        try
        {
            if (_perfil is null)
            {
                await Task.Delay(RetardoGuardado);
                _guardado = nuevo;
                if (_sesion.SesionActual?.Usuario is { } usuario)
                {
                    _sesion.ActualizarUsuario(usuario with { Nombre = nuevo.Nombre, Apellido = nuevo.Apellido, Correo = nuevo.Correo, Telefono = nuevo.Telefono });
                }
            }
            else
            {
                await GuardarEnServidorAsync(nuevo);
            }
        }
        catch (ServicioDatosException ex)
        {
            ErrorGuardado = ex.Message;
        }
        finally
        {
            Guardando = false;
            OnPropertyChanged(nameof(NombreGuardado));
            OnPropertyChanged(nameof(CorreoGuardado));
            OnPropertyChanged(nameof(Iniciales));
            OnPropertyChanged(nameof(TieneCambiosSinGuardar));
            OnPropertyChanged(nameof(PuedeGuardar));
        }

        if (ErrorGuardado is not null || ErrorCorreoServidor is not null)
        {
            // Se queda en edición con lo escrito para que el usuario corrija o descarte.
            return;
        }

        Restablecer();
        Editando = false;
        _notificador.Mostrar("Cambios guardados");
    }

    /// <summary>
    /// Primero los datos propios (los acepta para cualquier rol) y luego el correo, que el servidor solo admite del
    /// administrador: si lo rechaza, los demás datos ya quedaron guardados y el motivo se muestra bajo «Correo».
    /// </summary>
    private async Task GuardarEnServidorAsync(DatosPerfil nuevo)
    {
        if (nuevo.Nombre != _guardado.Nombre || nuevo.Apellido != _guardado.Apellido || nuevo.Telefono != _guardado.Telefono)
        {
            var usuario = await _perfil!.ActualizarDatosAsync(nuevo.Nombre, nuevo.Apellido, nuevo.Telefono);
            _guardado = _guardado with { Nombre = usuario.Nombre, Apellido = usuario.Apellido, Telefono = usuario.Telefono };
        }

        if (!string.Equals(nuevo.Correo, _guardado.Correo, StringComparison.OrdinalIgnoreCase))
        {
            try
            {
                var usuario = await _perfil!.CambiarCorreoAsync(nuevo.Correo);
                _guardado = _guardado with { Correo = usuario.Correo };
            }
            catch (ServicioDatosException ex)
            {
                ErrorCorreoServidor = MensajeCorreo(ex.Message);
            }
        }
    }

    internal static string MensajeCorreo(string mensajeServidor) =>
        mensajeServidor.Contains("Solo el administrador puede cambiar", StringComparison.OrdinalIgnoreCase)
            ? "Solo el administrador puede cambiar el correo."
            : mensajeServidor;

    [RelayCommand]
    private void AlternarSeguridad()
    {
        if (SeguridadAbierta)
        {
            CancelarContrasena();
        }
        else
        {
            SeguridadAbierta = true;
        }
    }

    [RelayCommand]
    private void CancelarContrasena()
    {
        SeguridadAbierta = false;
        ContrasenaActual = ContrasenaNueva = ContrasenaConfirmacion = string.Empty;
        ErrorContrasenaActual = ErrorContrasenaNueva = ErrorContrasena = null;
    }

    [RelayCommand]
    private async Task ActualizarContrasenaAsync()
    {
        if (!PuedeActualizarContrasena)
        {
            return;
        }

        ActualizandoContrasena = true;
        ErrorContrasenaActual = ErrorContrasenaNueva = ErrorContrasena = null;
        try
        {
            if (_perfil is null)
            {
                await Task.Delay(RetardoGuardado);
            }
            else
            {
                await _perfil.CambiarContrasenaAsync(ContrasenaActual, ContrasenaNueva);
            }
        }
        catch (ServicioDatosException ex)
        {
            // «La contraseña actual es incorrecta» va bajo «Contraseña actual»; las reglas de la nueva, bajo «Nueva contraseña».
            if (ex.Message.Contains("actual es incorrecta", StringComparison.OrdinalIgnoreCase))
            {
                ErrorContrasenaActual = ex.Message;
            }
            else if (ex.Message.Contains("nueva contraseña", StringComparison.OrdinalIgnoreCase))
            {
                ErrorContrasenaNueva = ex.Message;
            }
            else
            {
                ErrorContrasena = ex.Message;
            }

            return;
        }
        finally
        {
            ActualizandoContrasena = false;
        }

        CancelarContrasena();
        _notificador.Mostrar("Contraseña actualizada");
    }

    /// <summary>Botón de la cámara: abre el modal "Cambiar imagen".</summary>
    [RelayCommand]
    private void CambiarFoto() => _dialogos.Abrir(new CambiarFotoViewModel(Iniciales, Foto, ValidarFoto, _archivos, GuardarFotoAsync));

    /// <summary>Guarda la foto elegida; devuelve el mensaje de error para el modal o null si se guardó.</summary>
    private async Task<string?> GuardarFotoAsync(string foto)
    {
        if (_perfil is not null && foto != Foto)
        {
            try
            {
                foto = _codificarFoto(foto);
                await _perfil.GuardarFotoAsync(foto);
            }
            catch (ServicioDatosException ex)
            {
                return ex.Message;
            }
            catch (Exception ex) when (ex is IOException or NotSupportedException or UriFormatException or ArgumentException
                                           or InvalidOperationException or System.Runtime.InteropServices.COMException)
            {
                return "No se pudo leer la imagen. Selecciona otra foto JPG o PNG.";
            }
        }

        Foto = foto;
        _notificador.Mostrar("Foto actualizada");
        return null;
    }

    [RelayCommand]
    private async Task QuitarFotoAsync()
    {
        if (_perfil is not null)
        {
            try
            {
                await _perfil.GuardarFotoAsync(null);
            }
            catch (ServicioDatosException ex)
            {
                _notificador.Mostrar(ex.Message);
                return;
            }
        }

        Foto = null;
        _notificador.Mostrar("Foto eliminada");
    }

    public void ConfirmarSalida(Action continuar) =>
        _dialogos.Abrir(new SalirSinGuardarViewModel(() =>
        {
            Descartar();
            continuar();
        }));

    /// <summary>JPG o PNG de máximo 2 MB; devuelve el mensaje de error o null.</summary>
    public static string? ValidarFoto(string ruta)
    {
        var extension = Path.GetExtension(ruta).ToLowerInvariant();
        if (extension is not (".jpg" or ".jpeg" or ".png"))
        {
            return "Selecciona una imagen JPG o PNG.";
        }

        return new FileInfo(ruta).Length > TamanoMaximoFoto ? "La imagen no puede superar 2 MB." : null;
    }

    private ErroresPerfil Validar() => new(
        string.IsNullOrWhiteSpace(Nombre) ? "El nombre es obligatorio." : null,
        string.IsNullOrWhiteSpace(Apellido) ? "El apellido es obligatorio." : null,
        string.IsNullOrWhiteSpace(Correo) ? "El correo es obligatorio."
            : !Regex.IsMatch(Correo, @"^[^\s@]+@[^\s@]+\.[^\s@]+$") ? "Ingresa un correo válido." : null,
        !Telefono.Any(char.IsDigit) ? "El teléfono es obligatorio." : null);

    private ErroresPerfil ConErrorDelServidor(ErroresPerfil errores) =>
        errores.Correo is null && ErrorCorreoServidor is not null ? errores with { Correo = ErrorCorreoServidor } : errores;

    private void LimpiarErroresServidor()
    {
        ErrorCorreoServidor = null;
        ErrorGuardado = null;
    }

    private void Restablecer()
    {
        Nombre = _guardado.Nombre;
        Apellido = _guardado.Apellido;
        Correo = _guardado.Correo;
        Telefono = _guardado.Telefono;
    }

    private static string Inicial(string texto) => string.IsNullOrEmpty(texto) ? string.Empty : texto[..1].ToUpperInvariant();
}

/// <summary>Errores de validación de los datos personales.</summary>
public sealed record ErroresPerfil(string? Nombre, string? Apellido, string? Correo, string? Telefono)
{
    public static ErroresPerfil Ninguno { get; } = new(null, null, null, null);

    public bool HayErrores => Nombre is not null || Apellido is not null || Correo is not null || Telefono is not null;
}

/// <summary>Modal "Cambiar imagen" (profile-photo-modal, 460 px): vista previa, zona para elegir archivo y Guardar foto.</summary>
public sealed partial class CambiarFotoViewModel : DialogoViewModel
{
    private readonly Func<string, string?> _validar;
    private readonly ISelectorArchivos _archivos;
    private readonly Func<string, Task<string?>> _alGuardar;

    /// <param name="alGuardar">Guarda la foto y devuelve el mensaje de error (el modal sigue abierto) o null si se guardó.</param>
    public CambiarFotoViewModel(string iniciales, string? foto, Func<string, string?> validar, ISelectorArchivos archivos, Func<string, Task<string?>> alGuardar)
    {
        Iniciales = iniciales;
        Borrador = foto;
        _validar = validar;
        _archivos = archivos;
        _alGuardar = alGuardar;
    }

    public override double Ancho => 460;

    public string Iniciales { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TieneBorrador))]
    [NotifyCanExecuteChangedFor(nameof(GuardarCommand))]
    public partial string? Borrador { get; private set; }

    public bool TieneBorrador => Borrador is not null;

    [ObservableProperty]
    public partial string? Error { get; private set; }

    [RelayCommand]
    private void Seleccionar()
    {
        if (_archivos.SeleccionarImagen() is { } ruta)
        {
            Cargar(ruta);
        }
    }

    /// <summary>Archivo elegido o soltado sobre la zona de arrastre.</summary>
    public void Cargar(string ruta)
    {
        Error = _validar(ruta);
        if (Error is null)
        {
            Borrador = ruta;
        }
    }

    [RelayCommand(CanExecute = nameof(TieneBorrador))]
    private async Task GuardarAsync()
    {
        if (Borrador is { } foto)
        {
            Error = await _alGuardar(foto);
            if (Error is null)
            {
                Cerrar();
            }
        }
    }
}

/// <summary>Aviso "Tienes cambios sin guardar" (profile-leave-dialog).</summary>
public sealed partial class SalirSinGuardarViewModel(Action alSalir) : DialogoViewModel
{
    public override double Ancho => 460;

    [RelayCommand]
    private void SalirSinGuardar()
    {
        Cerrar();
        alSalir();
    }
}
