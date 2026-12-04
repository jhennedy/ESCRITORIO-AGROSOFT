using System.Globalization;
using Agrosoft.Core.Common;
using Agrosoft.Core.Users;
using Agrosoft.Infrastructure.Api;
using Agrosoft.Infrastructure.Api.Dtos;

namespace Agrosoft.Infrastructure.Users;

/// <summary>
/// Gestión de usuarios y programas de formación contra la API NestJS (PostgreSQL).
/// La autorización la decide el backend: si el usuario no tiene permiso, la API responde 403 y se informa.
/// </summary>
/// <remarks>Contrato documentado en docs/api/usuarios.md.</remarks>
public sealed class ApiUsuariosService(IApiClient api) : IUsuariosService
{
    /// <summary>Longitud mínima de contraseña que exige CreateUsuarioDto.</summary>
    public const int LongitudMinimaContrasena = 8;

    private const string SeparadorFicha = " · Ficha ";
    private IReadOnlyList<OpcionDto>? _catalogoProgramas;

    // ── Usuarios ──

    public async Task<IReadOnlyList<UsuarioRegistrado>> ObtenerUsuariosAsync(CancellationToken cancellationToken = default)
    {
        var dtos = await api.GetAsync<List<UsuarioGestionDto>>(ApiEndpoints.Usuarios, cancellationToken);

        // Un usuario sin rol reconocido no se puede representar en la tabla (el escritorio exige un rol).
        return dtos.Select(MapearUsuario).OfType<UsuarioRegistrado>().ToList();
    }

    public async Task<UsuarioRegistrado> CrearUsuarioAsync(Usuario usuario, string contrasenaTemporal, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(usuario);
        if (string.IsNullOrWhiteSpace(contrasenaTemporal) || contrasenaTemporal.Length < LongitudMinimaContrasena)
        {
            throw new ServicioDatosException(ErroresDatos.Invalido(
                $"La contraseña temporal es obligatoria y debe tener al menos {LongitudMinimaContrasena} caracteres."));
        }

        if (usuario.Rol == Rol.Administrador)
        {
            throw new ServicioDatosException(ErroresDatos.Invalido(
                "El servidor no permite crear administradores desde la aplicación. Crea el usuario con otro rol."));
        }

        string? programa = null;
        int? ficha = null;
        if (!string.IsNullOrWhiteSpace(usuario.ProgramaFormacion))
        {
            programa = await ResolverCodigoProgramaAsync(usuario.ProgramaFormacion, cancellationToken);
            ficha = LeerFicha(usuario.IdFicha);
        }

        if (usuario.Rol == Rol.Aprendiz && (programa is null || ficha is null))
        {
            throw new ServicioDatosException(ErroresDatos.Invalido("El programa de formación y el ID de ficha son obligatorios para un Aprendiz."));
        }

        var cuerpo = new CrearUsuarioRequestDto(
            usuario.Nombre.Trim(), usuario.Apellido.Trim(), usuario.Identificacion.Trim(), usuario.Correo.Trim(),
            contrasenaTemporal, Vacio(usuario.Telefono), CodigoRol(usuario.Rol), programa, ficha);

        var creado = await api.PostAsync<IdDto>(ApiEndpoints.Usuarios, cuerpo, cancellationToken);
        if (string.IsNullOrWhiteSpace(creado.Id))
        {
            throw new ServicioDatosException(ErroresDatos.RespuestaInvalida);
        }

        // Se relee el usuario desde la API para mostrar exactamente lo que quedó guardado en PostgreSQL.
        var usuarios = await ObtenerUsuariosAsync(cancellationToken);
        return usuarios.FirstOrDefault(u => u.Usuario.Id == creado.Id)
               ?? new UsuarioRegistrado(usuario with { Id = creado.Id }, SinIngreso);
    }

    public async Task<UsuarioRegistrado> GuardarUsuarioAsync(Usuario usuario, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(usuario);
        if (string.IsNullOrEmpty(usuario.Id))
        {
            // Crear exige contraseña: debe usarse CrearUsuarioAsync.
            throw new ServicioDatosException(ErroresDatos.Invalido("Para crear un usuario se necesita una contraseña temporal."));
        }

        var cuerpo = new ActualizarUsuarioRequestDto(
            Nombre: usuario.Nombre.Trim(),
            Apellido: usuario.Apellido.Trim(),
            Telefono: usuario.Telefono.Trim(),
            Identificacion: usuario.Identificacion.Trim(),
            Correo: usuario.Correo.Trim(),
            Rol: CodigoRol(usuario.Rol),
            Estado: CodigoEstado(usuario.Estado));

        var dto = await api.PatchAsync<UsuarioGestionDto>(ApiEndpoints.Usuario(usuario.Id), cuerpo, cancellationToken);
        return MapearUsuario(dto) ?? throw new ServicioDatosException(ErroresDatos.RespuestaInvalida);
    }

    public Task CambiarEstadoAsync(string usuarioId, EstadoUsuario estado, CancellationToken cancellationToken = default) =>
        api.EnviarAsync(HttpMethod.Patch, ApiEndpoints.Usuario(usuarioId), new ActualizarUsuarioRequestDto(Estado: CodigoEstado(estado)), cancellationToken);

    // ── Programas de formación ──

    public async Task<IReadOnlyList<ProgramaFormacion>> ObtenerProgramasAsync(CancellationToken cancellationToken = default)
    {
        var dtos = await api.GetAsync<List<ProgramaFormacionDto>>(ApiEndpoints.ProgramasFormacion, cancellationToken);
        return dtos.Where(d => !string.IsNullOrWhiteSpace(d.Id)).Select(MapearPrograma).ToList();
    }

    public async Task<ProgramaFormacion> GuardarProgramaAsync(ProgramaFormacion programa, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(programa);
        var cuerpo = new GuardarProgramaRequestDto(
            programa.NumeroFicha.Trim(),
            await ResolverCodigoProgramaAsync(programa.Nombre, cancellationToken),
            programa.Nivel,
            programa.FechaInicio.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            programa.FechaFin.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            programa.EnEjecucion ? EstadoProgramaActivo : EstadoProgramaFinalizado,
            programa.Aprendices);

        var dto = string.IsNullOrEmpty(programa.Id)
            ? await api.PostAsync<ProgramaFormacionDto>(ApiEndpoints.ProgramasFormacion, cuerpo, cancellationToken)
            : await api.PatchAsync<ProgramaFormacionDto>(ApiEndpoints.ProgramaFormacion(programa.Id), cuerpo, cancellationToken);
        return MapearPrograma(dto);
    }

    public Task EliminarProgramaAsync(string programaId, CancellationToken cancellationToken = default) =>
        api.EnviarAsync(HttpMethod.Delete, ApiEndpoints.ProgramaFormacion(programaId), cancellationToken: cancellationToken);

    /// <summary>
    /// Fichas registradas en la API («Nombre · Ficha N» → N). Si aún no hay ninguna, el catálogo de nombres del
    /// backend, para que el administrador escriba la ficha a mano.
    /// </summary>
    public async Task<IReadOnlyList<KeyValuePair<string, string>>> ObtenerOpcionesProgramaAsync(CancellationToken cancellationToken = default)
    {
        var programas = await ObtenerProgramasAsync(cancellationToken);
        if (programas.Count > 0)
        {
            return programas
                .Select(p => new KeyValuePair<string, string>($"{p.Nombre}{SeparadorFicha}{p.NumeroFicha}", p.NumeroFicha))
                .DistinctBy(p => p.Key)
                .ToList();
        }

        var catalogo = await ObtenerCatalogoProgramasAsync(cancellationToken);
        return catalogo.Select(o => new KeyValuePair<string, string>(o.Label ?? o.Value!, string.Empty)).ToList();
    }

    // ── Mapeos ──

    internal const string SinIngreso = "Sin ingreso";
    internal const string EstadoProgramaActivo = "activo";
    internal const string EstadoProgramaFinalizado = "finalizado";

    internal static UsuarioRegistrado? MapearUsuario(UsuarioGestionDto dto)
    {
        var basico = new UsuarioDto(dto.Id, dto.Nombre, dto.Apellido, dto.Correo, dto.Identificacion, dto.Telefono, dto.Rol, dto.Estado);
        if (!UsuarioMapper.TryMapear(basico, out var usuario))
        {
            return null;
        }

        usuario = usuario with
        {
            ProgramaFormacion = dto.ProgramaLabel ?? dto.ProgramaFormacion,
            IdFicha = dto.IdFicha,
        };

        var ultimoAcceso = dto.UltimoIngreso is { } fecha
            ? fecha.ToLocalTime().ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)
            : SinIngreso;
        return new UsuarioRegistrado(usuario, ultimoAcceso);
    }

    internal static ProgramaFormacion MapearPrograma(ProgramaFormacionDto dto) => new(
        dto.Id ?? string.Empty,
        dto.NombreLabel ?? dto.Nombre ?? string.Empty,
        dto.NumeroFicha ?? string.Empty,
        string.IsNullOrWhiteSpace(dto.Tipo) ? "Sin nivel" : dto.Tipo,
        !string.Equals(dto.Estado, EstadoProgramaFinalizado, StringComparison.OrdinalIgnoreCase),
        LeerFecha(dto.FechaInicio),
        LeerFecha(dto.FechaFin),
        Math.Max(0, dto.Aprendices ?? 0));

    internal static string CodigoRol(Rol rol) => rol switch
    {
        Rol.Administrador => "ADMINISTRADOR",
        Rol.Tecnico => "ENCARGADO_TECNICO",
        _ => "APRENDIZ",
    };

    internal static string CodigoEstado(EstadoUsuario estado) => estado == EstadoUsuario.Activo ? "activo" : "inactivo";

    /// <summary>Acepta "2026-01-15" o una fecha ISO completa. Sin fecha → <see cref="DateOnly.MinValue"/>.</summary>
    internal static DateOnly LeerFecha(string? valor)
    {
        if (string.IsNullOrWhiteSpace(valor))
        {
            return DateOnly.MinValue;
        }

        if (DateOnly.TryParseExact(valor, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var fecha))
        {
            return fecha;
        }

        return DateTimeOffset.TryParse(valor, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var instante)
            ? DateOnly.FromDateTime(instante.UtcDateTime)
            : DateOnly.MinValue;
    }

    private static int? LeerFicha(string? valor)
    {
        if (string.IsNullOrWhiteSpace(valor))
        {
            return null;
        }

        return int.TryParse(valor.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var ficha)
            ? ficha
            : throw new ServicioDatosException(ErroresDatos.Invalido("El ID de ficha debe ser un número entero."));
    }

    private static string? Vacio(string? texto) => string.IsNullOrWhiteSpace(texto) ? null : texto.Trim();

    /// <summary>
    /// El backend guarda el nombre del programa como un catálogo cerrado (enum). Se acepta el código ("ADSO"),
    /// la etiqueta ("Agricultores") o una opción del formulario ("Agricultores · Ficha 123").
    /// </summary>
    private async Task<string> ResolverCodigoProgramaAsync(string nombre, CancellationToken cancellationToken)
    {
        var texto = nombre.Trim();
        var separador = texto.IndexOf(SeparadorFicha, StringComparison.Ordinal);
        if (separador >= 0)
        {
            texto = texto[..separador].Trim();
        }

        var catalogo = await ObtenerCatalogoProgramasAsync(cancellationToken);
        var opcion = catalogo.FirstOrDefault(o =>
            string.Equals(o.Value, texto, StringComparison.OrdinalIgnoreCase)
            || string.Equals(o.Label, texto, StringComparison.CurrentCultureIgnoreCase));
        if (opcion?.Value is { } codigo)
        {
            return codigo;
        }

        var permitidos = string.Join(", ", catalogo.Select(o => $"{o.Label} ({o.Value})"));
        throw new ServicioDatosException(ErroresDatos.Invalido(
            $"El servidor solo admite estos programas de formación: {permitidos}."));
    }

    private async Task<IReadOnlyList<OpcionDto>> ObtenerCatalogoProgramasAsync(CancellationToken cancellationToken)
    {
        if (_catalogoProgramas is null)
        {
            var opciones = await api.GetAsync<List<OpcionDto>>(ApiEndpoints.ProgramasFormacionOpciones, cancellationToken);
            _catalogoProgramas = opciones.Where(o => !string.IsNullOrWhiteSpace(o.Value)).ToList();
        }

        return _catalogoProgramas;
    }
}
