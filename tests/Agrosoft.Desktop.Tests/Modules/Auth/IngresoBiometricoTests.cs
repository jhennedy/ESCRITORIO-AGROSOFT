using System.IO;
using Agrosoft.Core.Auth;
using Agrosoft.Core.Common;
using Agrosoft.Core.Users;
using Agrosoft.Desktop.Modules.Auth.Services;
using Agrosoft.Desktop.Modules.Auth.ViewModels;
using Microsoft.Extensions.Logging.Abstractions;

namespace Agrosoft.Desktop.Tests.Modules.Auth;

public class IngresoBiometricoTests
{
    private static readonly SesionUsuario SesionValida = new(
        new Usuario("1", "Maicol", "Laverde", "laverde@agrosoft.co", "", "", Rol.Administrador, EstadoUsuario.Activo),
        null, null, true);

    private sealed class ReconocedorFalso(string? persona) : IReconocedorBiometrico
    {
        public ModoBiometrico? UltimoModo { get; private set; }

        public Task<string?> ReconocerAsync(ModoBiometrico modo)
        {
            UltimoModo = modo;
            return Task.FromResult(persona);
        }
    }

    private sealed class AccesosEnMemoria : IAccesosBiometricos
    {
        public Dictionary<string, CredencialesLogin> Guardados { get; } = [];

        public CredencialesLogin? Obtener(string personaReconocida) => Guardados.GetValueOrDefault(personaReconocida);

        public void Guardar(string personaReconocida, CredencialesLogin credenciales) => Guardados[personaReconocida] = credenciales;

        public void Eliminar(string personaReconocida) => Guardados.Remove(personaReconocida);
    }

    private static LoginViewModel Crear(AuthServiceFalso auth, IReconocedorBiometrico? reconocedor, IAccesosBiometricos accesos) =>
        new(auth, new PreferenciasFalsas(), NullLogger<LoginViewModel>.Instance, biometria: reconocedor, accesosBiometricos: accesos);

    [Fact]
    public async Task PrimeraVez_NoIniciaSesion_YActivaElAccesoAlEntrarConContrasena()
    {
        var auth = new AuthServiceFalso(Result<SesionUsuario>.Exito(SesionValida));
        var accesos = new AccesosEnMemoria();
        var reconocedor = new ReconocedorFalso("Maicol Laverde");
        var vm = Crear(auth, reconocedor, accesos);

        await vm.IngresarConBiometriaCommand.ExecuteAsync("Rostro");

        Assert.Equal(ModoBiometrico.Rostro, reconocedor.UltimoModo);
        Assert.Null(auth.UltimasCredenciales);
        Assert.Contains("primera vez", vm.MensajeInformativo);

        vm.Correo = "laverde@agrosoft.co";
        vm.Contrasena = "Clave2026";
        await vm.IniciarSesionCommand.ExecuteAsync(null);

        Assert.Equal(new CredencialesLogin("laverde@agrosoft.co", "Clave2026"), accesos.Guardados["Maicol Laverde"]);
    }

    [Fact]
    public async Task ConAccesoGuardado_IniciaSesionConLaApi()
    {
        var auth = new AuthServiceFalso(Result<SesionUsuario>.Exito(SesionValida));
        var accesos = new AccesosEnMemoria();
        accesos.Guardar("Maicol Laverde", new CredencialesLogin("laverde@agrosoft.co", "Clave2026"));
        var vm = Crear(auth, new ReconocedorFalso("Maicol Laverde"), accesos);

        await vm.IngresarConBiometriaCommand.ExecuteAsync("voz");

        Assert.Equal("laverde@agrosoft.co", auth.UltimasCredenciales?.Correo);
        Assert.Null(vm.MensajeError);
        Assert.False(vm.EstaCargando);
    }

    [Fact]
    public async Task ContrasenaCambiada_BorraElAccesoGuardado()
    {
        var auth = new AuthServiceFalso(Result<SesionUsuario>.Fallo(ErroresAutenticacion.CredencialesInvalidas));
        var accesos = new AccesosEnMemoria();
        accesos.Guardar("Maicol Laverde", new CredencialesLogin("laverde@agrosoft.co", "Vieja2025"));
        var vm = Crear(auth, new ReconocedorFalso("Maicol Laverde"), accesos);

        await vm.IngresarConBiometriaCommand.ExecuteAsync("Postura");

        Assert.Empty(accesos.Guardados);
        Assert.Contains("contraseña cambió", vm.MensajeError);
    }

    [Fact]
    public async Task VentanaCancelada_NoHaceNada()
    {
        var auth = new AuthServiceFalso(Result<SesionUsuario>.Exito(SesionValida));
        var vm = Crear(auth, new ReconocedorFalso(null), new AccesosEnMemoria());

        await vm.IngresarConBiometriaCommand.ExecuteAsync("Rostro");

        Assert.Null(auth.UltimasCredenciales);
        Assert.Null(vm.MensajeError);
        Assert.Null(vm.MensajeInformativo);
    }

    [Fact]
    public async Task LoginNormal_SinReconocimientoPrevio_NoGuardaNada()
    {
        var accesos = new AccesosEnMemoria();
        var vm = Crear(new AuthServiceFalso(Result<SesionUsuario>.Exito(SesionValida)), new ReconocedorFalso("Maicol Laverde"), accesos);
        vm.Correo = "laverde@agrosoft.co";
        vm.Contrasena = "Clave2026";

        await vm.IniciarSesionCommand.ExecuteAsync(null);

        Assert.Empty(accesos.Guardados);
    }

    [Fact]
    public void Dpapi_GuardaCifradoYSoloLoLeeElMismoUsuario()
    {
        var ruta = Path.Combine(Path.GetTempPath(), $"agrosoft-biometria-{Guid.NewGuid():N}.dat");
        try
        {
            var almacen = new AccesosBiometricosDpapi(ruta);
            almacen.Guardar("Maicol Laverde", new CredencialesLogin("laverde@agrosoft.co", "Clave2026"));

            Assert.DoesNotContain("Clave2026", File.ReadAllText(ruta));
            Assert.Equal("laverde@agrosoft.co", new AccesosBiometricosDpapi(ruta).Obtener(" maicol laverde ")?.Correo);

            almacen.Eliminar("Maicol Laverde");
            Assert.Null(almacen.Obtener("Maicol Laverde"));
            Assert.False(File.Exists(ruta));
        }
        finally
        {
            File.Delete(ruta);
        }
    }
}
