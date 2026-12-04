using System.Net;
using System.Text.Json;
using Agrosoft.Core.Common;
using Agrosoft.Core.Users;
using Agrosoft.Infrastructure.Session;
using Agrosoft.Infrastructure.Tests.Api;
using Agrosoft.Infrastructure.Users;

namespace Agrosoft.Infrastructure.Tests.Users;

/// <summary>
/// Usuarios y programas contra el contrato real de NestJS (GestionUsuariosService.vista, CreateUsuarioDto,
/// ActualizarUsuarioAdminDto y ProgramasFormacionController).
/// </summary>
public class ApiUsuariosServiceTests
{
    private const string Usuarios = """
        [
          {"id":1,"nombre":"Carlos","apellido":"Mendoza","correo":"admin@agrosoft.co","telefono":"3101234567",
           "identificacion":"1023456789","estado":"activo","rol":"ADMINISTRADOR","rolLabel":"Administrador",
           "programaFormacion":null,"programaLabel":null,"idFicha":null,"ultimoIngreso":"2026-12-01T13:45:00.000Z","creadoEn":"2026-01-01T00:00:00.000Z"},
          {"id":2,"nombre":"Andrés","apellido":"Torres","correo":"aprendiz@agrosoft.co","telefono":null,
           "identificacion":"1145678901","estado":"inactivo","rol":"APRENDIZ","rolLabel":"Aprendiz",
           "programaFormacion":"ADSO","programaLabel":"Análisis y Desarrollo de Software","idFicha":2854791,"ultimoIngreso":null,"creadoEn":"2026-01-01T00:00:00.000Z"},
          {"id":3,"nombre":"Sin","apellido":"Rol","correo":"sinrol@agrosoft.co","telefono":null,"identificacion":"1",
           "estado":"pendiente","rol":null,"rolLabel":null,"programaFormacion":null,"programaLabel":null,"idFicha":null,"ultimoIngreso":null,"creadoEn":null}
        ]
        """;

    private const string Opciones = """[{"value":"ADSO","label":"Análisis y Desarrollo de Software"},{"value":"AGRICULTORES","label":"Agricultores"}]""";

    private const string Programa = """
        {"id":5,"numeroFicha":"2854791","nombre":"ADSO","nombreLabel":"Análisis y Desarrollo de Software","tipo":"Tecnólogo",
         "fechaInicio":"2026-01-15","fechaFin":"2027-06-30","estado":"activo","aprendices":28}
        """;

    private static readonly Usuario NuevoTecnico =
        new(string.Empty, "Laura", "Gómez", "laura@agrosoft.co", "1087654321", "", Rol.Tecnico, EstadoUsuario.Activo);

    private static ApiUsuariosService Servicio(ApiFalsa api) => new(api.Cliente(new SessionService()));

    [Fact]
    public async Task ObtenerUsuarios_MapeaLaVistaDelBackend()
    {
        var api = new ApiFalsa().Responder("GET usuarios", HttpStatusCode.OK, Usuarios);

        var usuarios = await Servicio(api).ObtenerUsuariosAsync();

        // El usuario sin rol no se puede representar y no se muestra.
        Assert.Equal(2, usuarios.Count);
        var admin = usuarios[0];
        Assert.Equal(("1", Rol.Administrador, EstadoUsuario.Activo, "1023456789"),
            (admin.Usuario.Id, admin.Usuario.Rol, admin.Usuario.Estado, admin.Usuario.Identificacion));
        Assert.Equal(new DateTimeOffset(2026, 12, 1, 13, 45, 0, TimeSpan.Zero).ToLocalTime().ToString("yyyy-MM-dd HH:mm"), admin.UltimoAcceso);

        var aprendiz = usuarios[1].Usuario;
        Assert.Equal((Rol.Aprendiz, EstadoUsuario.Inactivo, "Análisis y Desarrollo de Software", "2854791", ""),
            (aprendiz.Rol, aprendiz.Estado, aprendiz.ProgramaFormacion, aprendiz.IdFicha, aprendiz.Telefono));
        Assert.Equal("Sin ingreso", usuarios[1].UltimoAcceso);
    }

    [Fact]
    public async Task CrearUsuario_EnviaElContratoDeCreateUsuarioDtoYReleeLaLista()
    {
        var api = new ApiFalsa()
            .Responder("POST usuarios", HttpStatusCode.Created, """{"id":2,"passwordHash":"$2b$10$no-se-conserva"}""")
            .Responder("GET usuarios", HttpStatusCode.OK, Usuarios)
            .Responder("GET programas-formacion/opciones", HttpStatusCode.OK, Opciones);
        var aprendiz = NuevoTecnico with { Rol = Rol.Aprendiz, ProgramaFormacion = "Análisis y Desarrollo de Software · Ficha 2854791", IdFicha = "2854791" };

        var creado = await Servicio(api).CrearUsuarioAsync(aprendiz, "Temporal2026");

        var post = api.Solicitudes.Single(s => s.Metodo == HttpMethod.Post);
        using var cuerpo = JsonDocument.Parse(post.Cuerpo!);
        var campos = cuerpo.RootElement.EnumerateObject().ToDictionary(p => p.Name, p => p.Value.ToString());
        Assert.Equal(
            new Dictionary<string, string>
            {
                ["nombre"] = "Laura", ["apellido"] = "Gómez", ["identificacion"] = "1087654321", ["correo"] = "laura@agrosoft.co",
                ["password"] = "Temporal2026", ["rol"] = "APRENDIZ", ["programaFormacion"] = "ADSO", ["idFicha"] = "2854791",
            },
            campos);
        Assert.Equal(JsonValueKind.Number, cuerpo.RootElement.GetProperty("idFicha").ValueKind);

        // Lo mostrado es lo que quedó en la base (releído), no lo que se envió.
        Assert.Equal(("2", "Andrés"), (creado.Usuario.Id, creado.Usuario.Nombre));
    }

    [Theory]
    [InlineData("corta")]
    [InlineData("")]
    public async Task CrearUsuario_ContrasenaCorta_NoLlegaAlServidor(string contrasena)
    {
        var api = new ApiFalsa();

        var ex = await Assert.ThrowsAsync<ServicioDatosException>(() => Servicio(api).CrearUsuarioAsync(NuevoTecnico, contrasena));

        Assert.Contains("8 caracteres", ex.Message, StringComparison.Ordinal);
        Assert.Empty(api.Solicitudes);
    }

    [Fact]
    public async Task CrearAdministrador_SeExplicaQueElBackendNoLoPermite()
    {
        var api = new ApiFalsa();

        var ex = await Assert.ThrowsAsync<ServicioDatosException>(
            () => Servicio(api).CrearUsuarioAsync(NuevoTecnico with { Rol = Rol.Administrador }, "Temporal2026"));

        Assert.Contains("administradores", ex.Message, StringComparison.Ordinal);
        Assert.Empty(api.Solicitudes);
    }

    [Fact]
    public async Task CrearAprendiz_SinFicha_EsInvalido()
    {
        var api = new ApiFalsa().Responder("GET programas-formacion/opciones", HttpStatusCode.OK, Opciones);
        var aprendiz = NuevoTecnico with { Rol = Rol.Aprendiz, ProgramaFormacion = "Agricultores", IdFicha = "" };

        var ex = await Assert.ThrowsAsync<ServicioDatosException>(() => Servicio(api).CrearUsuarioAsync(aprendiz, "Temporal2026"));

        Assert.Contains("ID de ficha", ex.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(api.Solicitudes, s => s.Metodo == HttpMethod.Post);
    }

    [Fact]
    public async Task CorreoRepetido_MuestraElMensajeDelBackend()
    {
        var api = new ApiFalsa().Responder("POST usuarios", HttpStatusCode.Conflict,
            """{"statusCode":409,"message":"Ya existe un usuario con ese correo","error":"Conflict"}""");

        var ex = await Assert.ThrowsAsync<ServicioDatosException>(() => Servicio(api).CrearUsuarioAsync(NuevoTecnico, "Temporal2026"));

        Assert.Equal("Ya existe un usuario con ese correo", ex.Message);
    }

    [Fact]
    public async Task EditarUsuario_EnviaSoloCamposDeActualizarUsuarioAdminDto()
    {
        var api = new ApiFalsa().Responder("PATCH usuarios/2", HttpStatusCode.OK, """
            {"id":2,"nombre":"Andrés","apellido":"Torres","correo":"aprendiz@agrosoft.co","telefono":null,"identificacion":"1145678901",
             "estado":"activo","rol":"ENCARGADO_TECNICO","programaFormacion":"ADSO","programaLabel":"Análisis y Desarrollo de Software","idFicha":2854791,"ultimoIngreso":null}
            """);
        var usuario = new Usuario("2", "Andrés", "Torres", "aprendiz@agrosoft.co", "1145678901", "", Rol.Tecnico, EstadoUsuario.Activo, "x", "1");

        var guardado = await Servicio(api).GuardarUsuarioAsync(usuario);

        using var cuerpo = JsonDocument.Parse(api.Solicitudes.Single().Cuerpo!);
        Assert.Equal(["nombre", "apellido", "telefono", "identificacion", "correo", "rol", "estado"],
            cuerpo.RootElement.EnumerateObject().Select(p => p.Name));
        Assert.Equal("ENCARGADO_TECNICO", cuerpo.RootElement.GetProperty("rol").GetString());
        Assert.Equal(Rol.Tecnico, guardado.Usuario.Rol);
    }

    [Fact]
    public async Task CambiarEstado_EnviaSoloElEstado()
    {
        var api = new ApiFalsa().Responder("PATCH usuarios/6", HttpStatusCode.OK, "{}");

        await Servicio(api).CambiarEstadoAsync("6", EstadoUsuario.Inactivo);

        Assert.Equal("""{"estado":"inactivo"}""", api.Solicitudes.Single().Cuerpo);
    }

    [Fact]
    public async Task Programas_SeLeenYSeGuardanConElCatalogoDelBackend()
    {
        var api = new ApiFalsa()
            .Responder("GET programas-formacion", HttpStatusCode.OK, $"[{Programa}]")
            .Responder("GET programas-formacion/opciones", HttpStatusCode.OK, Opciones)
            .Responder("PATCH programas-formacion/5", HttpStatusCode.OK, Programa.Replace("\"activo\"", "\"finalizado\"", StringComparison.Ordinal));
        var servicio = Servicio(api);

        var programa = Assert.Single(await servicio.ObtenerProgramasAsync());
        Assert.Equal(("5", "Análisis y Desarrollo de Software", "2854791", "Tecnólogo", true, new DateOnly(2026, 1, 15), 28),
            (programa.Id, programa.Nombre, programa.NumeroFicha, programa.Nivel, programa.EnEjecucion, programa.FechaInicio, programa.Aprendices));

        var finalizado = await servicio.GuardarProgramaAsync(programa with { EnEjecucion = false });

        Assert.False(finalizado.EnEjecucion);
        using var cuerpo = JsonDocument.Parse(api.Solicitudes.Last().Cuerpo!);
        Assert.Equal(("ADSO", "finalizado", "2026-01-15", 28),
            (cuerpo.RootElement.GetProperty("nombre").GetString(), cuerpo.RootElement.GetProperty("estado").GetString(),
             cuerpo.RootElement.GetProperty("fechaInicio").GetString(), cuerpo.RootElement.GetProperty("cantidadAprendices").GetInt32()));
    }

    [Fact]
    public async Task ProgramaFueraDelCatalogo_SeRechazaConLasOpcionesPermitidas()
    {
        var api = new ApiFalsa().Responder("GET programas-formacion/opciones", HttpStatusCode.OK, Opciones);
        var programa = new ProgramaFormacion("", "Técnico en Cultivos", "3001122", "Técnico", true, new DateOnly(2026, 2, 1), new DateOnly(2027, 2, 1), 25);

        var ex = await Assert.ThrowsAsync<ServicioDatosException>(() => Servicio(api).GuardarProgramaAsync(programa));

        Assert.Contains("Agricultores (AGRICULTORES)", ex.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(api.Solicitudes, s => s.Metodo == HttpMethod.Post);
    }

    [Fact]
    public async Task OpcionesDePrograma_SalenDeLasFichasRegistradas()
    {
        var api = new ApiFalsa().Responder("GET programas-formacion", HttpStatusCode.OK, $"[{Programa}]");

        var opciones = await Servicio(api).ObtenerOpcionesProgramaAsync();

        Assert.Equal([new("Análisis y Desarrollo de Software · Ficha 2854791", "2854791")], opciones);
    }

    [Fact]
    public async Task EliminarPrograma_UsaDelete()
    {
        var api = new ApiFalsa().Responder("DELETE programas-formacion/5", HttpStatusCode.OK, "");

        await Servicio(api).EliminarProgramaAsync("5");

        Assert.Equal(HttpMethod.Delete, api.Solicitudes.Single().Metodo);
    }
}
