using System.ComponentModel;
using System.Globalization;
using Agrosoft.Core.Auth;
using Agrosoft.Core.Common;
using Agrosoft.Core.Finance;
using Agrosoft.Core.Inventory;
using Agrosoft.Core.Security;
using Agrosoft.Core.Users;
using Agrosoft.Desktop.Navigation.Models;
using Agrosoft.Desktop.Navigation.Services;
using Agrosoft.Desktop.Shared;
using Agrosoft.Desktop.Shared.Services;
using Agrosoft.Desktop.Shared.ViewModels;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Agrosoft.Desktop.Modules.Inventory.ViewModels;

/// <summary>Forma de ingresar el costo de una herramienta.</summary>
public enum ModoCosto
{
    TotalDelLote,
    PorUnidad,
}

/// <summary>
/// "Registrar insumo o herramienta" (UnifiedRegisterScreen de Inventario.tsx). Un solo formulario con dos tipos:
/// insumo (presentación, conversión a unidad de uso, stock y precios) y herramienta (compra por unidades, costo total
/// o por unidad y depreciación por horas). Calcula todo al vuelo, valida en vivo y deshabilita "Guardar" con errores.
/// Al crear un ítem registra el egreso de la compra en Finanzas.
/// </summary>
public sealed partial class ItemFormularioViewModel : PageViewModel
{
    public const string Obligatorio = "Este campo es obligatorio.";

    private static readonly HashSet<string> CamposCalculo =
    [
        nameof(Nombre), nameof(Categoria), nameof(Almacen), nameof(Presentacion), nameof(CantidadPresentacion),
        nameof(UnidadPresentacion), nameof(UnidadUso), nameof(StockPresentaciones), nameof(PrecioPresentacion),
        nameof(Minimo), nameof(Cantidad), nameof(FechaAdquisicion), nameof(Costo), nameof(ValorResidual),
        nameof(VidaUtilHoras), nameof(Depreciar), nameof(ModoCosto), nameof(Tipo),
    ];

    private readonly IInventarioService _inventario;
    private readonly IFinanzasService _finanzas;
    private readonly INavigationService _navegacion;
    private readonly INotificador _notificador;
    private readonly string _usuario;
    private readonly IReservasInventarioService? _catalogos;
    private readonly bool _datosLocales;
    private IReadOnlyList<string>? _categoriasInsumoServidor;
    private IReadOnlyList<string>? _categoriasHerramientaServidor;
    private ItemInventario? _original;
    private bool _cargando;

    public ItemFormularioViewModel(
        IInventarioService inventario,
        // Solo registra el egreso de demostración del prototipo cuando Inventario es simulado.
        [SoloEnModoSimulado] IFinanzasService finanzas,
        ISessionService sesion,
        IPermissionService permisos,
        INavigationService navegacion,
        INotificador notificador,
        IReservasInventarioService? catalogos = null,
        IOrigenDatos? origenDatos = null)
        : base(PageCatalog.Obtener(PageKey.RegistrarInsumo))
    {
        ArgumentNullException.ThrowIfNull(sesion);
        ArgumentNullException.ThrowIfNull(permisos);
        _inventario = inventario;
        _finanzas = finanzas;
        _navegacion = navegacion;
        _notificador = notificador;
        _catalogos = catalogos;
        _datosLocales = origenDatos?.EsSimulado(typeof(IInventarioService)) ?? true;
        // El prototipo registra el rol de quien hizo la compra ("Administrador").
        _usuario = sesion.SesionActual?.Usuario.Rol.ANombreVisible() ?? string.Empty;
        _cargando = true;
        Nombre = Descripcion = Proveedor = CostoUnitarioInsumo = string.Empty;
        Categoria = Almacen = Estado = TipoMaterial = Presentacion = UnidadPresentacion = UnidadUso = string.Empty;
        CantidadPresentacion = StockPresentaciones = PrecioPresentacion = Minimo = Cantidad = Costo = ValorResidual = VidaUtilHoras = string.Empty;
        AplicarEjemploInsumo();
        Cantidad = "10";
        Costo = "350000";
        ValorResidual = "0";
        VidaUtilHoras = "0";
        FechaAdquisicion = new DateTime(2026, 11, 9);
        _cargando = false;
        Recalcular();
    }

    public static IReadOnlyList<string> CategoriasInsumo { get; } = ["Fertilizante", "Agroquímico", "Semillas", "Protección"];

    public static IReadOnlyList<string> CategoriasHerramienta { get; } = ["Herramienta manual", "Herramienta motorizada", "Equipo de riego", "Maquinaria"];

    public IReadOnlyList<KeyValuePair<string, string>> Proveedores { get; private set; } =
        [KeyValuePair.Create(string.Empty, "Sin asignar"), KeyValuePair.Create("Agroinsumos del Huila", "Agroinsumos del Huila"), KeyValuePair.Create("Ferretería La Granja", "Ferretería La Granja")];

    public IReadOnlyList<string> Almacenes { get; private set; } = ["Bodega principal", "Taller"];

    public IReadOnlyList<string> Estados { get; } = ["Activo", "Inactivo", "De baja"];

    public IReadOnlyList<KeyValuePair<TipoItem, string>> Tipos { get; } =
        [KeyValuePair.Create(TipoItem.Insumo, "Insumo"), KeyValuePair.Create(TipoItem.Herramienta, "Herramienta")];

    public IReadOnlyList<string> TiposMaterial { get; } = ["Sólido", "Líquido", "Unidad"];

    public IReadOnlyList<string> Presentaciones { get; } = ["Bulto", "Botella", "Garrafa", "Caja", "Bolsa"];

    public IReadOnlyList<string> UnidadesPresentacion { get; } = ["kg", "g", "L", "ml", "und"];

    public IReadOnlyList<string> UnidadesUso { get; } = ["g", "kg", "ml", "L", "und"];

    public IReadOnlyList<string> Categorias => EsInsumo
        ? _categoriasInsumoServidor ?? CategoriasInsumo
        : _categoriasHerramientaServidor ?? CategoriasHerramienta;

    public bool EsEdicion => _original is not null;

    /// <summary>La API exige el proveedor; en modo simulado es opcional («Sin asignar») como en el prototipo.</summary>
    public bool ProveedorObligatorio => !_datosLocales;

    public string EtiquetaProveedor => _datosLocales ? "Proveedor (opcional)" : "Proveedor";

    /// <summary>Con datos reales no se crea el egreso en Finanzas (Finanzas aún es simulado): el texto no lo promete.</summary>
    public string NotaAlGuardar => _datosLocales
        ? "Al guardar se registra el ingreso en el inventario y el egreso de la compra en Finanzas."
        : "Al guardar se registra el ingreso en el inventario.";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(EsInsumo), nameof(EsHerramienta), nameof(Categorias))]
    public partial TipoItem Tipo { get; set; }

    public bool EsInsumo => Tipo == TipoItem.Insumo;

    public bool EsHerramienta => !EsInsumo;

    [ObservableProperty] public partial string Nombre { get; set; }

    [ObservableProperty] public partial string Categoria { get; set; }

    [ObservableProperty] public partial string Proveedor { get; set; }

    [ObservableProperty] public partial string Almacen { get; set; }

    [ObservableProperty] public partial string Estado { get; set; }

    [ObservableProperty] public partial string Descripcion { get; set; }

    [ObservableProperty] public partial string TipoMaterial { get; set; }

    [ObservableProperty] public partial string Presentacion { get; set; }

    [ObservableProperty] public partial string CantidadPresentacion { get; set; }

    [ObservableProperty] public partial string UnidadPresentacion { get; set; }

    [ObservableProperty] public partial string UnidadUso { get; set; }

    [ObservableProperty] public partial string StockPresentaciones { get; set; }

    [ObservableProperty] public partial string PrecioPresentacion { get; set; }

    [ObservableProperty] public partial string CostoUnitarioInsumo { get; set; }

    [ObservableProperty] public partial string Minimo { get; set; }

    [ObservableProperty] public partial string Cantidad { get; set; }

    [ObservableProperty] public partial DateTime? FechaAdquisicion { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(EtiquetaCosto))]
    public partial ModoCosto ModoCosto { get; set; }

    [ObservableProperty] public partial string Costo { get; set; }

    [ObservableProperty] public partial string ValorResidual { get; set; }

    [ObservableProperty] public partial string VidaUtilHoras { get; set; }

    [ObservableProperty] public partial bool Depreciar { get; set; }

    public string EtiquetaCosto => ModoCosto == ModoCosto.TotalDelLote ? "Costo total del lote" : "Costo por unidad";

    // ─── Calculados ───

    [ObservableProperty] public partial string FactorConversion { get; private set; } = string.Empty;

    [ObservableProperty] public partial string TextoConversion { get; private set; } = string.Empty;

    [ObservableProperty] public partial string StockUso { get; private set; } = string.Empty;

    [ObservableProperty] public partial string PrecioUso { get; private set; } = string.Empty;

    [ObservableProperty] public partial string ValorInventario { get; private set; } = string.Empty;

    [ObservableProperty] public partial string StockReservado { get; private set; } = string.Empty;

    [ObservableProperty] public partial bool AlertaMinimo { get; private set; }

    [ObservableProperty] public partial string CostoPorUnidad { get; private set; } = string.Empty;

    [ObservableProperty] public partial string TotalLote { get; private set; } = string.Empty;

    [ObservableProperty] public partial string DepreciacionPorHora { get; private set; } = string.Empty;

    [ObservableProperty] public partial string PluralPresentacion { get; private set; } = string.Empty;

    [ObservableProperty] public partial IReadOnlyList<KeyValuePair<string, string>> Resumen { get; private set; } = [];

    // ─── Errores ───

    [ObservableProperty] public partial string? ErrorNombre { get; private set; }

    [ObservableProperty] public partial string? ErrorCantidadPresentacion { get; private set; }

    [ObservableProperty] public partial string? ErrorCompatibilidad { get; private set; }

    [ObservableProperty] public partial string? ErrorStockPresentaciones { get; private set; }

    [ObservableProperty] public partial string? ErrorPrecioPresentacion { get; private set; }

    [ObservableProperty] public partial string? ErrorCantidad { get; private set; }

    [ObservableProperty] public partial string? ErrorFechaAdquisicion { get; private set; }

    [ObservableProperty] public partial string? ErrorCosto { get; private set; }

    [ObservableProperty] public partial string? ErrorValorResidual { get; private set; }

    [ObservableProperty] public partial string? ErrorVidaUtil { get; private set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(GuardarCommand))]
    public partial bool TieneErrores { get; private set; }

    public override async Task CargarAsync(CancellationToken cancellationToken = default)
    {
        if (!_datosLocales && _catalogos is not null)
        {
            await CargarCatalogosServidorAsync(cancellationToken);
        }

        if (Parametro is not string id || await _inventario.ObtenerItemAsync(id, cancellationToken) is not { } item)
        {
            return;
        }

        _original = item;
        _cargando = true;
        Tipo = item.EsInsumo ? TipoItem.Insumo : TipoItem.Herramienta;
        Nombre = item.Nombre;
        Categoria = Categorias.Contains(item.Categoria) ? item.Categoria : Categorias.FirstOrDefault() ?? string.Empty;
        Proveedor = item.Proveedor;
        Almacen = _datosLocales
            ? item.Almacen == "Taller" ? "Taller" : "Bodega principal"
            : Almacenes.Contains(item.Almacen) ? item.Almacen : Almacenes.FirstOrDefault() ?? string.Empty;
        Estado = item.Estado switch { EstadoItem.Inactivo => "Inactivo", EstadoItem.DeBaja => "De baja", _ => "Activo" };
        Descripcion = item.Descripcion;
        TipoMaterial = item.TipoMaterial == "No aplica" ? "Sólido" : item.TipoMaterial;
        Presentacion = item.Presentacion;
        CantidadPresentacion = Texto(item.CantidadPresentacion);
        UnidadPresentacion = item.UnidadPresentacion;
        UnidadUso = item.UnidadUso;
        StockPresentaciones = Texto(item.StockPresentaciones);
        PrecioPresentacion = Texto((double)(item.PrecioPresentacion == 0 ? 42000 : item.PrecioPresentacion));
        CostoUnitarioInsumo = item.EsInsumo && item.CostoUnitarioAdquisicion is { } cu ? Texto((double)cu) : string.Empty;
        Minimo = Texto(item.Minimo);
        Cantidad = item.EsInsumo ? "10" : Texto(item.StockPresentaciones);
        FechaAdquisicion = item.FechaAdquisicion?.ToDateTime(TimeOnly.MinValue) ?? new DateTime(2026, 11, 9);
        Costo = Texto((double)(item.CostoAdquisicion ?? 350000));
        ValorResidual = Texto((double)(item.ValorResidual ?? 0));
        VidaUtilHoras = Texto(item.VidaUtilHoras ?? 0);
        Depreciar = item.DepreciarPorHoras || item.VidaUtilHoras is > 0;
        ModoCosto = ModoCosto.TotalDelLote;
        _cargando = false;
        Recalcular();
    }

    /// <summary>Cambiar el tipo carga el ejemplo de ese tipo (changeType del prototipo).</summary>
    partial void OnTipoChanged(TipoItem value)
    {
        if (_cargando)
        {
            return;
        }

        _cargando = true;
        Depreciar = false;
        if (value == TipoItem.Insumo)
        {
            AplicarEjemploInsumo();
        }
        else
        {
            ModoCosto = ModoCosto.TotalDelLote;
            Nombre = "Pala punta redonda";
            Categoria = "Herramienta manual";
            Almacen = "Taller";
            Cantidad = "10";
            Costo = "350000";
            Minimo = "2";
            ValorResidual = "0";
            VidaUtilHoras = "0";
        }

        if (!_datosLocales)
        {
            // Los ejemplos del prototipo solo se mantienen si existen en los catálogos del servidor.
            Categoria = Categorias.Contains(Categoria) ? Categoria : Categorias.FirstOrDefault() ?? string.Empty;
            Almacen = Almacenes.Contains(Almacen) ? Almacen : Almacenes.FirstOrDefault() ?? string.Empty;
        }

        _cargando = false;
        Recalcular();
    }

    /// <summary>Elegir "Herramienta motorizada" sobre el ejemplo de la pala carga el ejemplo de la guadaña (changeCategory).</summary>
    partial void OnCategoriaChanged(string value)
    {
        if (_cargando || EsInsumo || value != "Herramienta motorizada" || Nombre != "Pala punta redonda")
        {
            return;
        }

        _cargando = true;
        ModoCosto = ModoCosto.PorUnidad;
        Depreciar = true;
        Nombre = "Guadaña a gasolina";
        Cantidad = "1";
        Costo = "2500000";
        Minimo = "0";
        ValorResidual = "300000";
        VidaUtilHoras = "440";
        _cargando = false;
        Recalcular();
    }

    /// <summary>Al cambiar la forma del costo se convierte el valor ingresado (changeCostMode).</summary>
    partial void OnModoCostoChanged(ModoCosto oldValue, ModoCosto newValue)
    {
        if (_cargando || oldValue == newValue)
        {
            return;
        }

        var cantidad = LeerEntero(Cantidad);
        var costo = Leer(Costo);
        if (cantidad is >= 1 && costo > 0)
        {
            _cargando = true;
            Costo = Texto(newValue == ModoCosto.PorUnidad ? costo / cantidad.Value : costo * cantidad.Value);
            _cargando = false;
        }
    }

    protected override void OnPropertyChanged(PropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (!_cargando && e.PropertyName is { } nombre && CamposCalculo.Contains(nombre))
        {
            Recalcular();
        }
    }

    [RelayCommand]
    private void AjustarCantidad(string? delta)
    {
        var paso = int.Parse(delta ?? "1", CultureInfo.InvariantCulture);
        Cantidad = Math.Max(1, (LeerEntero(Cantidad) ?? 1) + paso).ToString(CultureInfo.InvariantCulture);
    }

    private bool PuedeGuardar() => !TieneErrores;

    [RelayCommand(CanExecute = nameof(PuedeGuardar))]
    private async Task GuardarAsync()
    {
        Recalcular();
        if (TieneErrores)
        {
            return;
        }

        var item = await _inventario.GuardarItemAsync(CrearItem());

        // Con datos reales Finanzas sigue simulado: no se registra un egreso de demostración por la compra.
        if (_original is null && _datosLocales)
        {
            var compra = item.EsInsumo
                ? (decimal)Leer(StockPresentaciones) * (decimal)(Leer(CostoUnitarioInsumo) is > 0 and var c ? c : Leer(PrecioPresentacion))
                : (decimal)TotalLoteValor();
            var cantidad = LeerEntero(Cantidad) ?? 0;
            await _finanzas.RegistrarTransaccionAsync(new TransaccionFinanciera(
                string.Empty,
                (item.EsInsumo ? DateTime.Today : FechaAdquisicion!.Value).Date.AddHours(12),
                TipoTransaccion.Egreso,
                item.EsInsumo ? "Compra de insumos" : "Compra de herramientas",
                item.EsInsumo
                    ? $"{item.Nombre} · {Texto(Leer(StockPresentaciones))} {TextosInventario.PresentacionPlural(Presentacion)}"
                    : $"{item.Nombre} · {cantidad} {(cantidad == 1 ? "unidad" : "unidades")}",
                compra,
                "compra",
                $"INV-{DateTime.Now:HHmmss}",
                _usuario));
        }

        _notificador.Mostrar(_original is null ? $"{item.Nombre} registrado en el inventario" : $"{item.Nombre} actualizado");
        _navegacion.NavegarA(PageKey.Inventario);
    }

    [RelayCommand]
    private void Cancelar() => _navegacion.NavegarA(PageKey.Inventario);

    /// <summary>Las pestañas del formulario llevan a Inventario en la pestaña elegida.</summary>
    [RelayCommand]
    private void AbrirPestana(PestanaInventario pestana) => _navegacion.NavegarA(PageKey.Inventario, new AbrirInventario(pestana));

    public ItemInventario CrearItem()
    {
        var insumo = EsInsumo;
        var factor = FactorValor();
        var stock = Leer(StockPresentaciones);
        var cantidad = LeerEntero(Cantidad) ?? 0;
        var costoUnidad = CostoUnidadValor();
        var estado = Estado switch
        {
            "Inactivo" => EstadoItem.Inactivo,
            "De baja" => EstadoItem.DeBaja,
            // El formulario no ofrece «En mantenimiento»: si el ítem lo estaba y sigue activo, se conserva.
            _ when _original?.Estado == EstadoItem.Mantenimiento => EstadoItem.Mantenimiento,
            _ => EstadoItem.Activo,
        };
        return new ItemInventario(
            _original?.Id ?? string.Empty,
            Nombre.Trim(),
            Tipo,
            Categoria,
            Proveedor,
            Almacen,
            insumo ? TipoMaterial : "No aplica",
            estado,
            Descripcion,
            insumo ? Presentacion : "Unidad",
            insumo ? Leer(CantidadPresentacion) : 1,
            insumo ? UnidadPresentacion : "und",
            insumo ? UnidadUso : "und",
            insumo ? factor : 1,
            insumo ? stock : cantidad,
            insumo ? stock * factor : cantidad,
            _original?.Reservado ?? 0,
            Math.Max(0, Leer(Minimo) is var m && double.IsFinite(m) ? m : 0),
            insumo ? (decimal)Leer(PrecioPresentacion) : 0,
            insumo ? null : DateOnly.FromDateTime(FechaAdquisicion!.Value),
            insumo ? null : (decimal)TotalLoteValor(),
            !insumo && Depreciar ? (decimal)LeerCero(ValorResidual) : null,
            !insumo && Depreciar ? Leer(VidaUtilHoras) : null,
            _original?.HorasUsadas ?? 0,
            insumo ? (Leer(CostoUnitarioInsumo) is > 0 and var cu ? (decimal)cu : null) : (decimal)costoUnidad,
            !insumo && Depreciar,
            _original?.FechaMantenimiento,
            estado == EstadoItem.DeBaja ? _original?.FechaBaja ?? DateOnly.FromDateTime(DateTime.Today) : null);
    }

    /// <summary>
    /// Con datos reales las categorías, los proveedores y los almacenes salen del servidor (la API exige los tres).
    /// Los valores de ejemplo del prototipo se reemplazan por el primero de cada catálogo si no existen en el servidor.
    /// </summary>
    private async Task CargarCatalogosServidorAsync(CancellationToken cancellationToken)
    {
        var categorias = await _catalogos!.ObtenerCatalogoAsync(TipoCatalogo.Categoria, cancellationToken);
        var proveedores = await _catalogos.ObtenerCatalogoAsync(TipoCatalogo.Proveedor, cancellationToken);
        var almacenes = await _catalogos.ObtenerCatalogoAsync(TipoCatalogo.Almacen, cancellationToken);

        _cargando = true;
        _categoriasInsumoServidor = categorias.Where(c => c.Detalle != "Herramienta").Select(c => c.Nombre).ToList();
        _categoriasHerramientaServidor = categorias.Where(c => c.Detalle == "Herramienta").Select(c => c.Nombre).ToList();
        Proveedores = proveedores.Select(p => KeyValuePair.Create(p.Nombre, p.Nombre)).ToList();
        Almacenes = almacenes.Select(a => a.Nombre).ToList();
        OnPropertyChanged(nameof(Categorias));
        OnPropertyChanged(nameof(Proveedores));
        OnPropertyChanged(nameof(Almacenes));
        if (!Categorias.Contains(Categoria))
        {
            Categoria = Categorias.FirstOrDefault() ?? string.Empty;
        }

        if (!Almacenes.Contains(Almacen))
        {
            Almacen = Almacenes.FirstOrDefault() ?? string.Empty;
        }

        if (!Proveedores.Any(p => p.Key == Proveedor))
        {
            Proveedor = Proveedores.FirstOrDefault().Key ?? string.Empty;
        }

        _cargando = false;
        Recalcular();
    }

    private void AplicarEjemploInsumo()
    {
        Nombre = "Abono orgánico compostado";
        Categoria = "Fertilizante";
        Almacen = "Bodega principal";
        Estado = string.IsNullOrEmpty(Estado) ? "Activo" : Estado;
        TipoMaterial = "Sólido";
        Presentacion = "Bulto";
        CantidadPresentacion = "50";
        UnidadPresentacion = "kg";
        UnidadUso = "g";
        StockPresentaciones = "6";
        PrecioPresentacion = "42000";
        Minimo = "50000";
    }

    private void Recalcular()
    {
        if (_cargando)
        {
            return;
        }

        var cantidadPresentacion = Leer(CantidadPresentacion);
        var stock = Leer(StockPresentaciones);
        var precio = Leer(PrecioPresentacion);
        var compatibles = UnidadesCompatibles();
        var factor = FactorValor();
        var stockUso = stock > 0 ? stock * factor : 0;
        var precioUso = factor > 0 && precio > 0 ? precio / factor : 0;
        var valor = stock > 0 && precio > 0 ? stock * precio : 0;
        var cantidad = LeerEntero(Cantidad);
        var costo = Leer(Costo);
        var residual = LeerCero(ValorResidual);
        var vida = Leer(VidaUtilHoras);
        var costoUnidad = CostoUnidadValor();
        var porHora = Depreciar && vida > 0 && residual <= costoUnidad ? (costoUnidad - residual) / vida : 0;

        PluralPresentacion = TextosInventario.PresentacionPlural(Presentacion);
        FactorConversion = compatibles ? $"{Num(factor, 3)} {UnidadUso}" : "—";
        TextoConversion = compatibles
            ? $"1 {Presentacion.ToLowerInvariant()} = {Num(cantidadPresentacion, 2)} {UnidadPresentacion} = {Num(factor, 3)} {UnidadUso}"
            : string.Empty;
        StockUso = $"{Num(stockUso, 2)} {UnidadUso}";
        PrecioUso = $"{Moneda(precioUso)} / {UnidadUso}";
        ValorInventario = Moneda(valor);
        StockReservado = $"0 {UnidadUso}";
        AlertaMinimo = EsInsumo && stockUso <= LeerCero(Minimo);
        CostoPorUnidad = Moneda(costoUnidad);
        TotalLote = Moneda(TotalLoteValor());
        DepreciacionPorHora = $"{Moneda(porHora)} / hora";

        var insumo = EsInsumo;
        ErrorNombre = string.IsNullOrWhiteSpace(Nombre) ? Obligatorio : null;
        ErrorCantidadPresentacion = insumo && !(cantidadPresentacion > 0) ? Obligatorio : null;
        ErrorCompatibilidad = insumo && !compatibles ? "La unidad de uso no es compatible con la unidad de la presentación." : null;
        ErrorStockPresentaciones = insumo && !(stock >= 0) ? Obligatorio : null;
        ErrorPrecioPresentacion = insumo && !(precio > 0) ? "Ingresa el costo de la compra." : null;
        ErrorCantidad = !insumo && cantidad is not >= 1 ? "Ingresa cuántas unidades ingresan (número entero, mínimo 1)." : null;
        ErrorFechaAdquisicion = !insumo && FechaAdquisicion is null ? Obligatorio : null;
        ErrorCosto = !insumo && !(costo > 0) ? "Ingresa el costo de la compra." : null;
        ErrorValorResidual = !insumo && Depreciar && residual > costoUnidad ? "El valor residual no puede ser mayor que el costo por unidad." : null;
        ErrorVidaUtil = !insumo && Depreciar && !(vida > 0) ? "Ingresa la vida útil en horas." : null;
        TieneErrores = new[]
        {
            ErrorNombre, ErrorCantidadPresentacion, ErrorCompatibilidad, ErrorStockPresentaciones, ErrorPrecioPresentacion,
            ErrorCantidad, ErrorFechaAdquisicion, ErrorCosto, ErrorValorResidual, ErrorVidaUtil,
        }.Any(e => e is not null);

        var nombre = string.IsNullOrWhiteSpace(Nombre) ? "Sin nombre" : Nombre.Trim();
        Resumen = insumo
            ?
            [
                KeyValuePair.Create("Nombre", nombre),
                KeyValuePair.Create("Presentación", $"{Presentacion} de {Num(cantidadPresentacion, 2)} {UnidadPresentacion}"),
                KeyValuePair.Create("Stock", $"{Num(stock, 2)} {PluralPresentacion} · {Num(stockUso, 2)} {UnidadUso}"),
                KeyValuePair.Create("Precio de uso", PrecioUso),
                KeyValuePair.Create("Valor del inventario", ValorInventario),
            ]
            :
            [
                KeyValuePair.Create("Nombre", nombre),
                KeyValuePair.Create("Unidades", cantidad is >= 1 ? $"{cantidad} und" : "—"),
                KeyValuePair.Create("Costo por unidad", CostoPorUnidad),
                KeyValuePair.Create("Total de la compra", TotalLote),
                KeyValuePair.Create("Depreciación", Depreciar ? DepreciacionPorHora : "No se deprecia"),
            ];
    }

    private static string? Grupo(string unidad) => unidad switch
    {
        "kg" or "g" => "masa",
        "L" or "ml" => "volumen",
        "und" => "unidad",
        _ => null,
    };

    private bool UnidadesCompatibles() => Grupo(UnidadPresentacion) is { } g && g == Grupo(UnidadUso);

    private double FactorValor()
    {
        if (!UnidadesCompatibles() || !(Leer(CantidadPresentacion) > 0))
        {
            return 0;
        }

        var tasa = (UnidadPresentacion, UnidadUso) switch
        {
            var (a, b) when a == b => 1,
            ("kg", "g") or ("L", "ml") => 1000,
            ("g", "kg") or ("ml", "L") => 0.001,
            _ => 1,
        };
        return Leer(CantidadPresentacion) * tasa;
    }

    private double TotalLoteValor()
    {
        var cantidad = LeerEntero(Cantidad);
        var costo = Leer(Costo);
        if (cantidad is not >= 1 || !(costo > 0))
        {
            return 0;
        }

        return ModoCosto == ModoCosto.TotalDelLote ? costo : costo * cantidad.Value;
    }

    private double CostoUnidadValor() => LeerEntero(Cantidad) is { } c && c >= 1 ? TotalLoteValor() / c : 0;

    /// <summary>Número escrito por el usuario (acepta coma decimal); NaN si está vacío o no es válido.</summary>
    public static double Leer(string? texto) =>
        double.TryParse(texto?.Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : double.NaN;

    private static double LeerCero(string? texto) => Leer(texto) is var v && double.IsFinite(v) ? v : 0;

    /// <summary>Entero positivo (/^\d+$/ del prototipo), o null.</summary>
    public static int? LeerEntero(string? texto) =>
        texto is { Length: > 0 } t && t.All(char.IsAsciiDigit) && int.TryParse(t, NumberStyles.None, CultureInfo.InvariantCulture, out var v) ? v : null;

    private static string Texto(double valor) => valor.ToString("0.######", CultureInfo.InvariantCulture);

    private static string Num(double valor, int decimales) => double.IsFinite(valor) ? FormatoCo.Numero(valor, 0, decimales) : "0";

    private static string Moneda(double valor) => FormatoCo.Moneda(double.IsFinite(valor) ? (decimal)valor : 0);
}
