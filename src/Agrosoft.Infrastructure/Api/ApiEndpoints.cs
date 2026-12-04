namespace Agrosoft.Infrastructure.Api;

/// <summary>
/// Rutas relativas de la API NestJS (Agrosoft_Backend), centralizadas en un solo lugar.
/// </summary>
/// <remarks>
/// El contrato de cada ruta está documentado en docs/api/autenticacion.md.
/// </remarks>
public static class ApiEndpoints
{
    /// <summary>Nombre del HttpClient configurado para la API de Agrosoft.</summary>
    public const string NombreCliente = "AgrosoftApi";

    /// <summary>POST: inicio de sesión. Devuelve { token, usuario }.</summary>
    public const string AuthLogin = "auth/login";

    /// <summary>POST público: crea la cuenta "pendiente" y envía el código de verificación por correo.</summary>
    public const string AuthRegistro = "auth/register";

    /// <summary>POST público { correo, codigo }: activa la cuenta.</summary>
    public const string AuthVerificarCorreo = "auth/verificar-correo";

    /// <summary>POST público { correo }: código nuevo (429 si no han pasado 60 s).</summary>
    public const string AuthReenviarCodigo = "auth/reenviar-codigo";

    /// <summary>POST público { email }: envía el enlace de recuperación (misma respuesta exista o no la cuenta).</summary>
    public const string AuthOlvideContrasena = "auth/forgot-password";

    /// <summary>POST público { email, codigo, passwordNueva }: restablece con el código del correo (solo el escritorio).</summary>
    public const string AuthRestablecerConCodigo = "auth/reset-password-codigo";

    // ── Usuarios (identidad/usuarios: UsuariosController + GestionUsuariosService) ──

    /// <summary>GET: lista (JWT). POST: crear (exige contraseña; no admite rol ADMINISTRADOR).</summary>
    public const string Usuarios = "usuarios";

    /// <summary>PATCH: actualizar (el administrador edita todo; los demás solo su perfil). DELETE: solo administrador.</summary>
    public static string Usuario(string id) => $"usuarios/{Uri.EscapeDataString(id)}";

    /// <summary>PATCH (JWT): cambia la contraseña del usuario del token { passwordActual, passwordNueva }.</summary>
    public const string MiContrasena = "usuarios/me/password";

    // ── Programas de formación (formacion/programas-formacion) ──

    /// <summary>GET: lista (permiso usuarios.ver). POST: crear (administrador).</summary>
    public const string ProgramasFormacion = "programas-formacion";

    /// <summary>GET público: catálogo cerrado de nombres de programa [{ value, label }].</summary>
    public const string ProgramasFormacionOpciones = "programas-formacion/opciones";

    /// <summary>PATCH / DELETE (administrador).</summary>
    public static string ProgramaFormacion(string id) => $"programas-formacion/{Uri.EscapeDataString(id)}";

    // ── Territorio (territorio/* y produccion/cultivo). Ver docs/api/territorio.md ──

    /// <summary>GET (territorio.ver). POST (territorio.crear).</summary>
    public const string UnidadesProductivas = "unidades-productivas";

    /// <summary>GET (territorio.ver). PATCH (territorio.editar). DELETE (solo administrador; 409 si tiene lotes).</summary>
    public static string UnidadProductiva(string id) => $"unidades-productivas/{Uri.EscapeDataString(id)}";

    /// <summary>GET (territorio.ver). POST (territorio.crear).</summary>
    public const string Lotes = "lotes";

    /// <summary>GET (territorio.ver). PATCH (territorio.editar). DELETE (solo administrador; 409 con dependencias).</summary>
    public static string Lote(string id) => $"lotes/{Uri.EscapeDataString(id)}";

    /// <summary>GET (territorio.ver). POST (territorio.crear).</summary>
    public const string Sublotes = "sublotes";

    /// <summary>GET (territorio.ver). PATCH (territorio.editar). DELETE (solo administrador; 409 con dependencias).</summary>
    public static string Sublote(string id) => $"sublotes/{Uri.EscapeDataString(id)}";

    /// <summary>GET (territorio.ver). POST (territorio.crear).</summary>
    public const string Cultivos = "cultivos";

    /// <summary>GET (territorio.ver). PATCH (territorio.editar; guarda historial). DELETE (solo administrador; 409 con dependencias).</summary>
    public static string Cultivo(string id) => $"cultivos/{Uri.EscapeDataString(id)}";

    // ── Inventario (inventario/* y catalogos/*). Ver docs/api/inventario.md ──

    /// <summary>GET (inventario.ver). POST (inventario.crear).</summary>
    public const string Insumos = "insumos";

    /// <summary>GET (inventario.ver). PUT (inventario.editar). DELETE (inventario.eliminar; borrado lógico).</summary>
    public static string Insumo(string id) => $"insumos/{Uri.EscapeDataString(id)}";

    /// <summary>GET / POST (inventario.ver / inventario.crear). PATCH y DELETE en Categoria(id).</summary>
    public const string Categorias = "categorias";

    public static string Categoria(string id) => $"categorias/{Uri.EscapeDataString(id)}";

    /// <summary>GET / POST. PATCH y DELETE en Proveedor(id).</summary>
    public const string Proveedores = "proveedores";

    public static string Proveedor(string id) => $"proveedores/{Uri.EscapeDataString(id)}";

    /// <summary>GET / POST. PUT y DELETE en Almacen(id).</summary>
    public const string Almacenes = "almacenes";

    public static string Almacen(string id) => $"almacenes/{Uri.EscapeDataString(id)}";

    /// <summary>POST (inventario.crear): registra el movimiento y actualiza el stock del insumo.</summary>
    public const string MovimientosInsumos = "movimientos-insumos";

    /// <summary>GET (inventario.ver): kárdex de un insumo.</summary>
    public static string MovimientosDeInsumo(string insumoId) => $"movimientos-insumos/insumo/{Uri.EscapeDataString(insumoId)}";

    // ── Actividades (lectura que usa Inventario para las reservas) ──

    /// <summary>GET (actividades.ver).</summary>
    public const string Actividades = "actividades";

    /// <summary>GET (actividades.ver): insumos reservados por la actividad (los crea POST /actividades).</summary>
    public static string ReservasDeActividad(string actividadId) => $"actividades/{Uri.EscapeDataString(actividadId)}/insumos-reserva";

    /// <summary>GET (actividades.ver): herramientas asignadas a la actividad.</summary>
    public static string HerramientasDeActividad(string actividadId) => $"actividades/{Uri.EscapeDataString(actividadId)}/herramientas";

    /// <summary>GET (actividades.ver): responsables de la actividad, con nombre.</summary>
    public static string ResponsablesDeActividad(string actividadId) => $"actividades/{Uri.EscapeDataString(actividadId)}/responsables";

    // ── Actividades (produccion/actividad). Ver docs/api/actividades.md ──

    /// <summary>GET (actividades.ver): actividad con responsables, reservas, usos, servicios, historial y costos. PATCH (actividades.editar).</summary>
    public static string Actividad(string id) => $"actividades/{Uri.EscapeDataString(id)}";

    /// <summary>POST (actividades.editar): descuenta lo usado, libera las reservas y suma los costos al cultivo.</summary>
    public static string CompletarActividad(string id) => $"actividades/{Uri.EscapeDataString(id)}/completar";

    /// <summary>POST (actividades.editar): servicio o maquinaria contratada.</summary>
    public static string ServiciosDeActividad(string id) => $"actividades/{Uri.EscapeDataString(id)}/servicios";

    /// <summary>GET (actividades.ver) / POST (actividades.editar): evidencias con imágenes en base64.</summary>
    public static string EvidenciasDeActividad(string id) => $"actividades/{Uri.EscapeDataString(id)}/evidencias";

    /// <summary>DELETE (actividades.eliminar): solo actividades pendientes sin insumos usados, servicios ni cosechas.</summary>
    public static string EliminarActividad(string id) => Actividad(id);

    // ── Tareas del calendario (produccion/tarea-calendario). Ver docs/api/actividades.md (AC5) ──

    /// <summary>GET (actividades.ver). POST (actividades.crear).</summary>
    public const string TareasCalendario = "tareas-calendario";

    /// <summary>PATCH (actividades.editar). DELETE (actividades.eliminar; borrado lógico).</summary>
    public static string TareaCalendario(string id) => $"tareas-calendario/{Uri.EscapeDataString(id)}";

    // ── Control fitosanitario (produccion/control_fitosanitario). Ver docs/api/fitosanitario.md ──

    /// <summary>GET (fitosanitario.ver). POST (fitosanitario.crear; avisa a los administradores).</summary>
    public const string Contingencias = "contingencias";

    /// <summary>GET con fotografías (fitosanitario.ver). PATCH (fitosanitario.editar). DELETE (fitosanitario.eliminar; borrado lógico).</summary>
    public static string Contingencia(string id) => $"contingencias/{Uri.EscapeDataString(id)}";

    /// <summary>GET (fitosanitario.ver). POST (fitosanitario.crear; el del administrador nace aprobado).</summary>
    public const string Tratamientos = "tratamientos-fitosanitarios";

    /// <summary>GET (fitosanitario.ver). PATCH (fitosanitario.editar; aprobado: solo el estado).</summary>
    public static string Tratamiento(string id) => $"tratamientos-fitosanitarios/{Uri.EscapeDataString(id)}";

    /// <summary>POST (fitosanitario.aprobar; solo administrador): { decision: aprobado | rechazado, observaciones }.</summary>
    public static string AprobacionTratamiento(string id) => $"tratamientos-fitosanitarios/{Uri.EscapeDataString(id)}/aprobacion";

    /// <summary>GET (wiki.ver): catálogo de EPA.</summary>
    public const string Epas = "epas";

    /// <summary>
    /// GET (wiki.ver): fichas del catálogo público de AgroVisión (enfermedades, plagas y deficiencias del café), que el
    /// backend consulta en https://agrovision.sbs/api/public/v1/catalog. Solo lectura.
    /// </summary>
    public const string CatalogoAgroVision = "agrovision/catalogo";

    // ── Producción (produccion/lote-produccion y catalogos/productos_agro). Ver docs/api/produccion.md ──

    /// <summary>GET (produccion.ver). POST (produccion.crear): el costo sale de lo acumulado por el cultivo.</summary>
    public const string LotesProduccion = "lotes-produccion";

    /// <summary>PATCH (produccion.editar; los kg no bajan de lo vendido). DELETE (produccion.eliminar; no si ya tiene ventas).</summary>
    public static string LoteProduccion(string id) => $"lotes-produccion/{Uri.EscapeDataString(id)}";

    /// <summary>GET (produccion.ver). POST (produccion.crear).</summary>
    public const string ProductosAgro = "productos_agro";

    // ── Ventas y clientes (comercial/ventas e identidad/clientes). Ver docs/api/ventas.md ──

    /// <summary>GET (ventas.ver). POST (ventas.crear): descuenta los kg de las cosechas y genera la factura.</summary>
    public const string Ventas = "ventas";

    /// <summary>GET (ventas.ver).</summary>
    public static string Venta(string id) => $"ventas/{Uri.EscapeDataString(id)}";

    /// <summary>POST (ventas.editar): pago que no supera el saldo.</summary>
    public static string PagosDeVenta(string id) => $"ventas/{Uri.EscapeDataString(id)}/pagos";

    /// <summary>POST (ventas.eliminar): anula con motivo y reintegra los kg.</summary>
    public static string AnularVenta(string id) => $"ventas/{Uri.EscapeDataString(id)}/anular";

    /// <summary>GET (ventas.ver). POST (ventas.crear).</summary>
    public const string Clientes = "clientes";

    /// <summary>PATCH (ventas.editar). DELETE (ventas.eliminar; 409 si tiene ventas).</summary>
    public static string Cliente(string id) => $"clientes/{Uri.EscapeDataString(id)}";

    // ── Finanzas (comercial/transacciones_financieras y metas_produccion). Ver docs/api/finanzas.md ──

    /// <summary>GET (finanzas.ver). POST (finanzas.crear): transacción manual.</summary>
    public const string Transacciones = "transacciones-financieras";

    /// <summary>POST (finanzas.crear): genera las transacciones de ventas, compras y actividades sin duplicar.</summary>
    public const string GenerarTransacciones = "transacciones-financieras/generar";

    /// <summary>GET (finanzas.ver): metas con su avance. POST (finanzas.definir_metas): crea o actualiza.</summary>
    public const string MetasProduccion = "metas-produccion";

    // ── Notificaciones del usuario autenticado (identidad/notificaciones). Ver docs/api/notificaciones.md ──

    /// <summary>GET: las del usuario del token (más recientes primero; ?limite=1..200).</summary>
    public const string Notificaciones = "notificaciones";

    /// <summary>GET: { noLeidas }.</summary>
    public const string ConteoNotificaciones = "notificaciones/conteo";

    /// <summary>PATCH: marca todas como leídas.</summary>
    public const string LeerTodasNotificaciones = "notificaciones/leer-todas";

    /// <summary>PATCH: marca una como leída.</summary>
    public static string NotificacionLeida(string id) => $"notificaciones/{Uri.EscapeDataString(id)}/leida";

    // ── Wiki (fichas EPA de produccion/epa). Ver docs/api/wiki.md ──

    /// <summary>PATCH (wiki.editar) / DELETE (wiki.eliminar) de una ficha.</summary>
    public static string Epa(string id) => $"epas/{Uri.EscapeDataString(id)}";

    // ── Sensores IoT (iot/monitoreo y tipos-sensores). Ver docs/api/sensores.md ──

    /// <summary>GET (sensores.ver) / POST (sensores.gestionar).</summary>
    public const string Sensores = "sensores";

    /// <summary>PATCH / DELETE (sensores.gestionar) de un sensor.</summary>
    public static string Sensor(string id) => $"sensores/{Uri.EscapeDataString(id)}";

    /// <summary>GET (sensores.ver): lecturas de las últimas N horas, de la más antigua a la más nueva.</summary>
    public static string LecturasSensor(string id, int horas) => $"sensores/{Uri.EscapeDataString(id)}/lecturas?horas={horas}";

    /// <summary>GET (sensores.ver): alertas, de la más reciente a la más antigua.</summary>
    public const string AlertasSensores = "sensor-alertas";

    /// <summary>GET (sensores.tipos; el aprendiz no lo tiene) / POST (sensores.gestionar).</summary>
    public const string TiposSensores = "tipos-sensores";

    /// <summary>PATCH (sensores.gestionar) de un tipo.</summary>
    public static string TipoSensor(string id) => $"tipos-sensores/{Uri.EscapeDataString(id)}";

    /// <summary>GET (sensores.ver) / POST (sensores.gestionar): configuraciones de conexión con el broker.</summary>
    public const string ConfiguracionesIot = "iot-global-config";

    /// <summary>PATCH (sensores.gestionar) de una configuración.</summary>
    public static string ConfiguracionIot(string id) => $"iot-global-config/{Uri.EscapeDataString(id)}";

    /// <summary>POST (sensores.gestionar): comprueba por TCP que el broker responde.</summary>
    public static string EstadoConfiguracionIot(string id) => $"iot-global-config/{Uri.EscapeDataString(id)}/estado";

    public static string EscucharIot(string topico, int segundos) =>
        $"iot-global-config/escuchar?topico={Uri.EscapeDataString(topico)}&espera={segundos.ToString(System.Globalization.CultureInfo.InvariantCulture)}";

    public const string ProbarConexionIot = "iot-global-config/probar";
}
