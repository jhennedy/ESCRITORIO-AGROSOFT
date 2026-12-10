using Agrosoft.Core.Security;
using Agrosoft.Core.Sensors;
using Agrosoft.Core.Users;
using Agrosoft.Desktop.Modules.Sensors.ViewModels;
using Agrosoft.Desktop.Navigation.Models;
using Agrosoft.Desktop.Shared.Controls.Charts;
using Agrosoft.Desktop.Shared.Services;
using Agrosoft.Desktop.Shared.ViewModels;
using Agrosoft.Infrastructure.Sensors;
using Agrosoft.Infrastructure.Territory;

namespace Agrosoft.Desktop.Tests.Modules.Sensors;

/// <summary>Sensores IoT (Sensores.tsx).</summary>
public class SensoresViewModelTests
{
    private sealed class SelectorFalso : ISelectorArchivos
    {
        public string? SeleccionarImagen() => @"C:\fotos\sonda.png";

        public string? GuardarComo(string nombreSugerido, string filtro) => null;
    }

    private sealed record Contexto(SensoresViewModel Pagina, DemoSensoresService Datos, DialogService Dialogos, Notificador Notificador);

    private static async Task<Contexto> CrearAsync(Rol rol, string? cultivoActivo = null)
    {
        var datos = new DemoSensoresService();
        var dialogos = new DialogService();
        var notificador = new Notificador();
        var contexto = new ContextoCultivoService(new DemoTerritorioService());
        if (cultivoActivo is not null)
        {
            await contexto.SeleccionarAsync(cultivoActivo);
        }

        var pagina = new SensoresViewModel(datos, Sesiones.Con(rol), new PermissionService(), dialogos, notificador, contexto, new SelectorFalso());
        pagina.Inicializar(PageKey.Sensores, null);
        await pagina.CargarAsync();
        return new(pagina, datos, dialogos, notificador);
    }

    [Fact]
    public async Task Monitoreo_ResumenAvisosYTarjetas()
    {
        var c = await CrearAsync(Rol.Aprendiz);

        Assert.Equal(("5 de 6", 3, 2, 1), (c.Pagina.Activos, c.Pagina.EnRango, c.Pagina.FueraDeRango, c.Pagina.Desconectados));
        Assert.Equal(2, c.Pagina.Avisos.Count);
        Assert.Equal("Exceso de temperatura: 31,6 °C", c.Pagina.Avisos[0].Titulo);
        Assert.Equal(6, c.Pagina.Tarjetas.Count);
        Assert.Equal(("31,6", "Fuera de rango"), (c.Pagina.Tarjetas[0].Valor, c.Pagina.Tarjetas[0].Estado.Texto));
        Assert.Equal("25.629", c.Pagina.Tarjetas.Single(t => t.Sensor.Id == "light-greenhouse").Valor);
        Assert.Equal("Alertas (2)", c.Pagina.TextoPestanaAlertas);
    }

    [Fact]
    public async Task Permisos_SoloAdministradorGestionaYVeConexion()
    {
        var admin = await CrearAsync(Rol.Administrador);
        var tecnico = await CrearAsync(Rol.Tecnico);
        var aprendiz = await CrearAsync(Rol.Aprendiz);

        Assert.Equal((true, true, true), (admin.Pagina.PuedeGestionar, admin.Pagina.VerConexion, admin.Pagina.MostrarRegistrar));
        Assert.Equal((false, false, false), (tecnico.Pagina.PuedeGestionar, tecnico.Pagina.VerConexion, tecnico.Pagina.MostrarRegistrar));
        Assert.Equal((false, false), (aprendiz.Pagina.PuedeGestionar, aprendiz.Pagina.VerConexion));

        await tecnico.Pagina.RegistrarCommand.ExecuteAsync(null);
        Assert.Null(tecnico.Pagina.Registro);
    }

    [Fact]
    public async Task Filtros_UnidadLimitaLotesYEstado()
    {
        var c = await CrearAsync(Rol.Tecnico);

        c.Pagina.FiltroUnidad = "Pancoger";
        Assert.Equal(["all", "Lote 1"], c.Pagina.OpcionesLote.Select(o => o.Key));
        Assert.Equal(["temp-pancoger", "soil-1b"], c.Pagina.Tarjetas.Select(t => t.Sensor.Id));

        c.Pagina.FiltroEstado = nameof(EstadoSensor.Desconectado);
        Assert.Equal(["soil-1b"], c.Pagina.Tarjetas.Select(t => t.Sensor.Id));

        c.Pagina.FiltroTipo = "Luminosidad";
        Assert.True(c.Pagina.SinCoincidencias);
    }

    [Fact]
    public async Task ConCultivoActivo_SoloSusSensoresYAvisosCalculados()
    {
        var c = await CrearAsync(Rol.Administrador, cultivoActivo: "crop-2");

        Assert.Equal(["soil-1b"], c.Pagina.Tarjetas.Select(t => t.Sensor.Id));
        Assert.Empty(c.Pagina.Avisos);
        Assert.Equal("Alertas (0)", c.Pagina.TextoPestanaAlertas);
        Assert.True(c.Pagina.SinAlertas);

        await c.Pagina.RegistrarCommand.ExecuteAsync(null);
        Assert.True(c.Pagina.Registro!.Bloqueado);
        Assert.Equal(("Pancoger", "Maíz"), (c.Pagina.Registro.UnidadProductiva, c.Pagina.Registro.CultivoNombre));
    }

    [Fact]
    public async Task Alertas_FiltrosPorSensorLoteYTipo()
    {
        var c = await CrearAsync(Rol.Tecnico);
        c.Pagina.IrAPestanaCommand.Execute(PestanaSensores.Alertas);

        Assert.Equal("Alertas de sensores", c.Pagina.TituloPagina);
        Assert.Equal(6, c.Pagina.FilasAlertas.Count);
        Assert.Equal("08/11/2026 19:13:05", c.Pagina.FilasAlertas[0].Fecha);

        c.Pagina.FiltroAlertaSensor = "Temperatura invernadero";
        Assert.Equal(3, c.Pagina.FilasAlertas.Count);
        c.Pagina.FiltroAlertaTipo = "Déficit";
        Assert.Equal(["19,4 °C"], c.Pagina.FilasAlertas.Select(f => f.Medido));
        c.Pagina.FiltroAlertaLote = "Lote 1";
        Assert.True(c.Pagina.SinAlertas);
    }

    [Fact]
    public async Task Registrar_CreaSensorYRegistro()
    {
        var c = await CrearAsync(Rol.Administrador);
        await c.Pagina.RegistrarCommand.ExecuteAsync(null);
        var registro = c.Pagina.Registro!;
        Assert.Equal("Registrar sensor", c.Pagina.TituloPagina);
        Assert.True(c.Pagina.PuedeVolverInterno);

        registro.Nombre = "Humedad relativa Pancoger";
        registro.Codigo = "HRA-PAN-007";
        registro.Tipo = "Humedad relativa (%)";
        registro.UnidadProductiva = "Pancoger";
        registro.Lote = "Lote 1 (Pancoger)";
        registro.CultivoNombre = "Fríjol";
        registro.Minimo = "60";
        registro.Maximo = "80";
        Assert.Equal("Óptimo 60 – 80 %", registro.TextoOptimo);
        await registro.GuardarCommand.ExecuteAsync(null);

        Assert.Null(c.Pagina.Registro);
        Assert.Equal("Sensor guardado", c.Notificador.Mensaje);
        var creado = Assert.Single(c.Pagina.Tarjetas, t => t.Sensor.Codigo == "HRA-PAN-007").Sensor;
        Assert.Equal((70d, EstadoSensor.EnRango, "Lote 1 · Fríjol"), (creado.Valor, creado.Estado, creado.Ubicacion));
        Assert.Contains(await c.Datos.ObtenerRegistradosAsync(), r => r.Codigo == "HRA-PAN-007" && r.Rango == "60 - 80 %");
        Assert.Equal("6 de 7", c.Pagina.Activos);
    }

    [Fact]
    public async Task Detalle_EditarConectarYEliminar()
    {
        var c = await CrearAsync(Rol.Administrador);
        await c.Pagina.AbrirCommand.ExecuteAsync(c.Pagina.Tarjetas.Single(t => t.Sensor.Id == "temp-greenhouse"));
        var detalle = c.Pagina.Detalle!;
        Assert.Equal(("Conectado", true), (detalle.Conexion.Texto, detalle.FueraDeRango));
        Assert.Equal(9, detalle.Historico.Count);
        Assert.Equal(["30,9", "30,7", "30,2", "29,8", "29,6"], detalle.Lecturas.Select(l => l.Valor));
        Assert.Equal([true, true, true, false, false], detalle.Lecturas.Select(l => l.FueraDeRango));
        Assert.Equal("20 – 30 °C", detalle.Datos[0].Value);

        // Editar: al ampliar el rango el sensor queda en rango.
        await detalle.EditarCommand.ExecuteAsync(null);
        Assert.Equal("Editar sensor", c.Pagina.TituloPagina);
        c.Pagina.Registro!.Maximo = "33";
        await c.Pagina.Registro.GuardarCommand.ExecuteAsync(null);
        detalle = c.Pagina.Detalle!;
        Assert.Null(c.Pagina.Registro);
        Assert.Equal((33d, false), (detalle.Sensor.Maximo, detalle.FueraDeRango));

        await detalle.AlternarConexionCommand.ExecuteAsync(null);
        detalle = c.Pagina.Detalle!;
        Assert.Equal(("Desconectado", "Conectar", "Desconectado ahora"), (detalle.Conexion.Texto, detalle.TextoConexion, detalle.Sensor.Actualizado));

        var eliminar = detalle.EliminarCommand.ExecuteAsync(null);
        var confirmacion = Assert.IsType<ConfirmacionViewModel>(c.Dialogos.Actual);
        confirmacion.ConfirmarCommand.Execute(null);
        await eliminar;
        Assert.Null(c.Pagina.Detalle);
        Assert.Equal("Sensor eliminado", c.Notificador.Mensaje);
        Assert.DoesNotContain(c.Pagina.Tarjetas, t => t.Sensor.Id == "temp-greenhouse");
        Assert.DoesNotContain(await c.Datos.ObtenerRegistradosAsync(), r => r.Codigo == "TMP-INV-001");
    }

    [Fact]
    public async Task Detalle_VolverInternoYFiltroDeFechas()
    {
        var c = await CrearAsync(Rol.Aprendiz);
        await c.Pagina.AbrirCommand.ExecuteAsync(c.Pagina.Tarjetas[1]);
        var detalle = c.Pagina.Detalle!;
        Assert.False(detalle.PuedeGestionar);

        detalle.Desde = new DateTime(2026, 11, 9);
        Assert.True(detalle.SinLecturas);
        detalle.Desde = new DateTime(2026, 11, 8);
        Assert.Equal(5, detalle.Lecturas.Count);

        c.Pagina.VolverInterno();
        Assert.Null(c.Pagina.Detalle);
        Assert.False(c.Pagina.PuedeVolverInterno);
    }

    [Fact]
    public async Task Tipos_YConexion()
    {
        var c = await CrearAsync(Rol.Administrador);
        c.Pagina.IrAPestanaCommand.Execute(PestanaSensores.Tipos);
        Assert.Equal(4, c.Pagina.Tipos.Count);

        await c.Pagina.GuardarTipoCommand.ExecuteAsync(null);
        Assert.Equal(4, c.Pagina.Tipos.Count);

        c.Pagina.NombreTipo = "pH";
        c.Pagina.MedidaTipo = "pH";
        c.Pagina.DecimalesTipo = "2";
        c.Pagina.ElegirImagenTipoCommand.Execute(null);
        Assert.Equal("sonda.png", c.Pagina.ImagenTipo);
        await c.Pagina.GuardarTipoCommand.ExecuteAsync(null);
        Assert.Equal(("pH", "2", "10 min", "Sin descripción"), (c.Pagina.Tipos[0].Nombre, c.Pagina.Tipos[0].Decimales, c.Pagina.Tipos[0].TiempoVida, c.Pagina.Tipos[0].Descripcion));
        Assert.Equal(string.Empty, c.Pagina.NombreTipo);

        c.Pagina.IrAPestanaCommand.Execute(PestanaSensores.Conexion);
        c.Pagina.Conexion.Servidor = "192.168.1.10";
        c.Pagina.Conexion.Contrasena = "secreta";
        await c.Pagina.GuardarConexionCommand.ExecuteAsync(null);
        Assert.Equal("Conexión guardada", c.Pagina.Conexion.TextoGuardar);
        var guardada = await c.Datos.ObtenerConexionAsync();
        Assert.Equal(("192.168.1.10", true), (guardada.Servidor, guardada.TieneContrasena));

        c.Pagina.CancelarConexionCommand.Execute(null);
        Assert.Equal(PestanaSensores.Monitoreo, c.Pagina.Pestana);
    }

    [Fact]
    public void GraficoLineaRango_EscalaRedonda()
    {
        Assert.Equal((15d, 35d, 5d), GraficoLineaRango.Escala([23.8, 22.4, 19.4, 31.8], 20, 30));
        Assert.Equal((10000d, 40000d, 10000d), GraficoLineaRango.Escala([18000, 25629], 10000, 40000));
    }

    [Fact]
    public async Task Avisos_GlobalesSeCalculanDeLosSensoresFueraDeRango()
    {
        var c = await CrearAsync(Rol.Administrador);

        Assert.Equal(
            ["Temperatura invernadero (Hortalizas · Lote 3 · Tomate). Umbral máximo 30 °C. Notificado al encargado del cultivo.",
             "Humedad del suelo 3A (Hortalizas · Lote 3 · Sublote 3A). Umbral mínimo 35 %. Notificado al encargado del cultivo."],
            c.Pagina.Avisos.Select(a => a.Texto));
        c.Pagina.Dispose();
    }

    [Fact]
    public void Registro_ConOpcionesReales_UsaLaPrimeraOpcionSiElValorDelPrototipoNoExiste()
    {
        var opciones = new OpcionesSensores(["Humedad del suelo (%)"], ["EMQX"], ["Hortalizas"], ["Lote Norte (Hortalizas)"], ["Sin sublote"], ["Tomate", "Sin cultivo"]);

        var registro = new RegistroSensorViewModel(null, null, [], (_, _) => Task.CompletedTask, () => { }, opciones);

        Assert.Equal(("Humedad del suelo (%)", "%", "EMQX", "Lote Norte (Hortalizas)", "Tomate"),
            (registro.Tipo, registro.Medida, registro.Configuracion, registro.Lote, registro.CultivoNombre));
        Assert.Equal(opciones.Lotes, registro.Lotes);
    }

    [Fact]
    public async Task Registro_SinTiposEnLaBase_AvisaYNoIntentaGuardar()
    {
        var opciones = new OpcionesSensores([], ["EMQX"], ["Hortalizas"], ["Lote Norte (Hortalizas)"], ["Sin sublote"], ["Tomate"]);
        var guardados = 0;
        var registro = new RegistroSensorViewModel(null, null, [], (_, _) => { guardados++; return Task.CompletedTask; }, () => { }, opciones);

        Assert.True(registro.SinTipos);
        Assert.Equal(string.Empty, registro.Tipo);
        await registro.GuardarCommand.ExecuteAsync(null);
        Assert.Equal(0, guardados);
    }

    [Fact]
    public async Task Conexion_ProbarUsaElServicioYLaContrasenaSoloSeEnviaUnaVez()
    {
        var c = await CrearAsync(Rol.Administrador);
        var conexion = c.Pagina.Conexion;
        conexion.Servidor = "broker.local";
        conexion.Puerto = "8883";

        await conexion.ProbarCommand.ExecuteAsync(null);
        Assert.Equal((true, "Conexión correcta"), (conexion.Probada, conexion.MensajePrueba));

        conexion.Nombre = "EMQX";
        conexion.Contrasena = "secreta";
        Assert.Equal("secreta", conexion.AModelo().NuevaContrasena);
        await c.Pagina.GuardarConexionCommand.ExecuteAsync(null);
        Assert.Equal((string.Empty, true, null), (conexion.Contrasena, conexion.AModelo().TieneContrasena, conexion.AModelo().NuevaContrasena));
        c.Pagina.Dispose();
    }

    [Fact]
    public void Ultima_lectura_de_otro_dia_muestra_la_fecha()
    {
        var hoy = new DateTime(2026, 12, 9);
        DateTimeOffset A(int dia, int h, int m) => new(new DateTime(2026, 12, dia, h, m, 12, DateTimeKind.Local));
        string Hora(int dia, int h, int m, string formato) => A(dia, h, m).ToLocalTime().ToString(formato, TextosSensores.Cultura);

        Assert.Equal("Sin lecturas", TextosSensores.UltimaLectura(null, hoy));
        Assert.Equal($"Última lectura: {Hora(9, 8, 5, "hh:mm:ss tt")}", TextosSensores.UltimaLectura(A(9, 8, 5), hoy));
        Assert.Equal($"Última lectura: ayer {Hora(8, 13, 40, "hh:mm tt")}", TextosSensores.UltimaLectura(A(8, 13, 40), hoy));
        Assert.Equal($"Última lectura: 04/12/2026 {Hora(4, 1, 55, "hh:mm tt")}", TextosSensores.UltimaLectura(A(4, 1, 55), hoy));
    }

    [Fact]
    public async Task Ultima_lectura_y_estado_del_broker_vienen_del_servicio()
    {
        var c = await CrearAsync(Rol.Administrador);

        Assert.Contains("08:05:52", c.Pagina.TextoUltimaLectura, StringComparison.Ordinal);
        var conexion = c.Pagina.Conexion;
        Assert.Equal(("Conectado", "Local (sin internet)", "5 de 6", "12", "19:14:05"),
            (conexion.TextoEstadoBroker, conexion.Red, conexion.SensoresEscuchando, conexion.MensajesUltimoMinuto, conexion.UltimoMensaje));

        conexion.CargarEstado(new EstadoBroker(false, "Internet (TLS)", 0, 12, 0, null));
        Assert.Equal(("Desconectado", "0 de 12", "—"), (conexion.TextoEstadoBroker, conexion.SensoresEscuchando, conexion.UltimoMensaje));
        c.Pagina.Dispose();
    }

    [Fact]
    public async Task Escuchar_topico_muestra_el_mensaje_o_el_motivo()
    {
        var c = await CrearAsync(Rol.Administrador);
        await c.Pagina.RegistrarCommand.ExecuteAsync(null);
        var registro = c.Pagina.Registro!;
        registro.Topico = "agrosoft/estacion1/temperatura";

        await registro.EscucharCommand.ExecuteAsync(null);
        Assert.Equal(("{\"valor\": 30.0, \"unidad\": \"°C\"}", "Recibido 19:14:05", false),
            (registro.MensajeConsola, registro.TextoRecibido, registro.Escuchando));

        registro.Escuchador = t => Task.FromResult(new MensajeEscuchado(false, t, string.Empty, null, "No llegó ningún mensaje a ese tópico."));
        await registro.EscucharCommand.ExecuteAsync(null);
        Assert.Equal(("Sin mensajes", string.Empty), (registro.MensajeConsola, registro.TextoRecibido));
        Assert.StartsWith("No llegó ningún mensaje", registro.AvisoEscucha, StringComparison.Ordinal);

        registro.Escuchador = _ => Task.FromResult(new MensajeEscuchado(true, "agrosoft/estacion1/datos", "{\"temperatura\":24}",
            new DateTimeOffset(DateTime.Today.AddHours(10)), string.Empty));
        await registro.EscucharCommand.ExecuteAsync(null);
        Assert.Equal("Recibido 10:00:00 en agrosoft/estacion1/datos", registro.TextoRecibido);
        c.Pagina.Dispose();
    }
}
