using System.Globalization;
using Agrosoft.Core.Common;
using Agrosoft.Core.Sales;
using Agrosoft.Infrastructure.Api;
using Agrosoft.Infrastructure.Api.Dtos;

namespace Agrosoft.Infrastructure.Sales;

/// <summary>
/// Ventas, pagos, anulaciones y clientes contra la API NestJS.
/// </summary>
/// <remarks>
/// <para>Contrato en docs/api/ventas.md. El servidor calcula subtotal, total, costo y estado; descuenta los kg de cada
/// cosecha (lote de producción) y genera la factura AGS-000000. Un pago no puede superar el saldo, y anular reintegra
/// los kg.</para>
/// <para>Guardar una venta existente compara con la del servidor: los pagos nuevos se registran con POST :id/pagos y el
/// paso a «Anulada» con POST :id/anular.</para>
/// <para>Las compras y el saldo pendiente de cada cliente se calculan con sus ventas no anuladas.</para>
/// </remarks>
public sealed class ApiVentasService(IApiClient api) : IVentasService
{
    public async Task<IReadOnlyList<Venta>> ObtenerVentasAsync(CancellationToken cancellationToken = default)
    {
        var ventas = api.GetAsync<List<VentaApiDto>>(ApiEndpoints.Ventas, cancellationToken);
        var contexto = ContextoAsync(cancellationToken);
        await Task.WhenAll(ventas, contexto);
        return ventas.Result
            .Where(v => !string.IsNullOrEmpty(v.Id))
            .OrderBy(v => v.Fecha)
            .Select(v => Mapear(v, contexto.Result))
            .ToList();
    }

    public async Task<Venta> GuardarVentaAsync(Venta venta, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(venta);
        VentaApiDto dto;
        if (LeerId(venta.Id) is null)
        {
            var clienteId = LeerId(venta.ClienteId)
                ?? throw new ServicioDatosException(ErroresDatos.Invalido("Selecciona el cliente."));
            var detalles = venta.Lineas.Select(l => new LineaVentaRequestDto(
                    LeerId(l.LoteId) ?? throw new ServicioDatosException(ErroresDatos.Invalido($"La cosecha «{l.Producto}» no está registrada en el servidor.")),
                    l.Cantidad,
                    l.PrecioKg))
                .ToList();
            dto = await api.PostAsync<VentaApiDto>(
                ApiEndpoints.Ventas,
                new CrearVentaRequestDto(
                    new DateTimeOffset(venta.FechaHora).ToString("yyyy-MM-dd'T'HH:mm:sszzz", CultureInfo.InvariantCulture),
                    clienteId,
                    venta.Descuento > 0 ? venta.Descuento : null,
                    venta.Impuestos > 0 ? venta.Impuestos : null,
                    detalles),
                cancellationToken);
        }
        else
        {
            dto = await api.GetAsync<VentaApiDto>(ApiEndpoints.Venta(venta.Id), cancellationToken);
            foreach (var pago in venta.Pagos.Skip(dto.Pagos?.Count ?? 0))
            {
                dto = await api.PostAsync<VentaApiDto>(
                    ApiEndpoints.PagosDeVenta(venta.Id),
                    new RegistrarPagoRequestDto(pago.Metodo, pago.Monto, SinReferencia(pago.Referencia) ? null : pago.Referencia.Trim()),
                    cancellationToken);
            }

            if (venta.Estado == EstadoVenta.Anulada && dto.Estado != "anulada")
            {
                dto = await api.PostAsync<VentaApiDto>(
                    ApiEndpoints.AnularVenta(venta.Id),
                    new AnularVentaRequestDto(venta.Anulacion?.Motivo.Trim() is { Length: > 0 } motivo ? motivo : "Sin motivo"),
                    cancellationToken);
            }
        }

        return Mapear(dto, await ContextoAsync(cancellationToken));
    }

    public async Task<IReadOnlyList<ClienteComercial>> ObtenerClientesAsync(CancellationToken cancellationToken = default)
    {
        var clientes = api.GetAsync<List<ClienteApiDto>>(ApiEndpoints.Clientes, cancellationToken);
        var ventas = api.GetAsync<List<VentaApiDto>>(ApiEndpoints.Ventas, cancellationToken);
        await Task.WhenAll(clientes, ventas);
        return clientes.Result
            .Where(c => !string.IsNullOrEmpty(c.Id))
            .Select(c => MapearCliente(c, ventas.Result))
            .ToList();
    }

    public async Task<ClienteComercial> GuardarClienteAsync(ClienteComercial cliente, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(cliente);
        var cuerpo = new GuardarClienteRequestDto(
            cliente.Nombre.Trim(),
            cliente.TipoId is "NIT" or "CC" ? cliente.TipoId : null,
            Texto(cliente.Identificacion),
            Texto(cliente.Telefono),
            Texto(cliente.Correo),
            Texto(cliente.Direccion),
            Texto(cliente.Notas));
        var dto = LeerId(cliente.Id) is null
            ? await api.PostAsync<ClienteApiDto>(ApiEndpoints.Clientes, cuerpo, cancellationToken)
            : await api.PatchAsync<ClienteApiDto>(ApiEndpoints.Cliente(cliente.Id), cuerpo, cancellationToken);
        return MapearCliente(dto, []);
    }

    // ── Contexto para mapear las líneas: cosecha → ubicación y calidad; usuario → nombre ──

    internal sealed record Contexto(
        IReadOnlyList<LoteProduccionApiDto> Cosechas,
        IReadOnlyList<LoteApiDto> Lotes,
        IReadOnlyList<UnidadProductivaDto> Unidades,
        IReadOnlyDictionary<string, string> Usuarios);

    private async Task<Contexto> ContextoAsync(CancellationToken cancellationToken)
    {
        var cosechas = api.GetAsync<List<LoteProduccionApiDto>>(ApiEndpoints.LotesProduccion, cancellationToken);
        var lotes = api.GetAsync<List<LoteApiDto>>(ApiEndpoints.Lotes, cancellationToken);
        var unidades = api.GetAsync<List<UnidadProductivaDto>>(ApiEndpoints.UnidadesProductivas, cancellationToken);
        var usuarios = UsuariosAsync(cancellationToken);
        await Task.WhenAll(cosechas, lotes, unidades, usuarios);
        return new Contexto(cosechas.Result, lotes.Result, unidades.Result, usuarios.Result);
    }

    private async Task<IReadOnlyDictionary<string, string>> UsuariosAsync(CancellationToken cancellationToken)
    {
        try
        {
            var usuarios = await api.GetAsync<List<UsuarioGestionDto>>(ApiEndpoints.Usuarios, cancellationToken);
            return usuarios.Where(u => !string.IsNullOrEmpty(u.Id)).ToDictionary(u => u.Id!, u => $"{u.Nombre} {u.Apellido}".Trim());
        }
        catch (ServicioDatosException ex) when (ex.Error.Codigo == ErroresDatos.SinPermiso.Codigo)
        {
            return new Dictionary<string, string>();
        }
    }

    // ── Mapeos (internos para las pruebas) ──

    internal static Venta Mapear(VentaApiDto dto, Contexto contexto)
    {
        var lineas = (dto.Detalles ?? []).Select(d => MapearLinea(d, contexto)).ToList();
        var fechaHora = (dto.Fecha ?? DateTimeOffset.Now).ToLocalTime().DateTime;
        var cantidad = lineas.Sum(l => l.Cantidad);
        var total = dto.Total ?? 0;
        var primera = (dto.Detalles ?? []).FirstOrDefault();
        var cosecha = contexto.Cosechas.FirstOrDefault(c => c.Id == primera?.LoteProduccionId);
        var lote = contexto.Lotes.FirstOrDefault(l => l.Id == cosecha?.LoteId);
        var unidad = contexto.Unidades.FirstOrDefault(u => u.Id == lote?.UnidadProductivaId);
        var factura = dto.Factura is { Numero: { } numero } f ? $"{f.Prefijo ?? "AGS"}-{numero}" : $"AGS-{dto.Id?.PadLeft(6, '0')}";
        return new Venta(
            dto.Id ?? string.Empty,
            factura,
            primera?.LoteProduccionId ?? string.Empty,
            unidad?.Nombre ?? string.Empty,
            string.Join(", ", lineas.Select(l => l.Producto)),
            cantidad,
            "kg",
            cantidad > 0 ? Math.Round(total / (decimal)cantidad) : 0,
            total,
            dto.Cliente ?? string.Empty,
            dto.ClienteId ?? string.Empty,
            DateOnly.FromDateTime(fechaHora),
            fechaHora,
            dto.Vendedor ?? string.Empty,
            LeerEstado(dto.Estado),
            lineas,
            dto.Subtotal ?? 0,
            dto.Descuento ?? 0,
            dto.Impuestos ?? 0,
            dto.Pagado ?? 0,
            dto.Costo ?? 0,
            (dto.Pagos ?? []).Select(p => new PagoVenta(
                p.Id ?? string.Empty,
                DateOnly.FromDateTime((p.Fecha ?? DateTimeOffset.Now).ToLocalTime().DateTime),
                p.Metodo ?? string.Empty,
                p.Monto ?? 0,
                p.Moneda ?? "COP",
                string.IsNullOrWhiteSpace(p.Referencia) ? "Sin referencia" : p.Referencia)).ToList(),
            dto.Anulacion is { } a
                ? new AnulacionVenta(
                    a.Motivo ?? string.Empty,
                    (a.Fecha ?? DateTimeOffset.Now).ToLocalTime().DateTime,
                    a.UsuarioId is { } uid && contexto.Usuarios.TryGetValue(uid, out var nombre) ? nombre : string.Empty)
                : null,
            unidad?.Id,
            cosecha?.LoteId,
            cosecha?.SubLoteId,
            primera?.CultivoId ?? cosecha?.CultivoId);
    }

    private static LineaVenta MapearLinea(DetalleVentaApiDto d, Contexto contexto)
    {
        var cosecha = contexto.Cosechas.FirstOrDefault(c => c.Id == d.LoteProduccionId);
        var lote = contexto.Lotes.FirstOrDefault(l => l.Id == cosecha?.LoteId);
        var unidad = contexto.Unidades.FirstOrDefault(u => u.Id == lote?.UnidadProductivaId);
        var producto = InventarioCosechas.NormalizarNombre(d.Producto ?? string.Empty);
        var calidad = cosecha?.Calidad switch
        {
            "excelente" => "Primera",
            "buena" or null => "Segunda",
            _ => "Tercera",
        };
        return new LineaVenta(
            d.LoteProduccionId ?? string.Empty,
            producto,
            d.LoteProduccionId ?? string.Empty,
            producto,
            unidad?.Nombre ?? string.Empty,
            calidad,
            d.CantidadKg ?? 0,
            d.PrecioUnitarioKg ?? 0,
            d.CostoUnitarioKg ?? 0);
    }

    internal static ClienteComercial MapearCliente(ClienteApiDto dto, IReadOnlyList<VentaApiDto> ventas)
    {
        var suyas = ventas.Where(v => v.ClienteId == dto.Id && v.Estado != "anulada").ToList();
        var identificacion = dto.Identificacion ?? string.Empty;
        return new ClienteComercial(
            dto.Id ?? string.Empty,
            dto.Nombre ?? string.Empty,
            identificacion,
            dto.TipoIdentificacion ?? (identificacion.Contains('-', StringComparison.Ordinal) ? "NIT" : "CC"),
            dto.Telefono ?? string.Empty,
            dto.Email ?? string.Empty,
            dto.Direccion ?? string.Empty,
            dto.Notas ?? string.Empty,
            suyas.Count,
            suyas.Sum(v => Math.Max(0, (v.Total ?? 0) - (v.Pagado ?? 0))));
    }

    internal static EstadoVenta LeerEstado(string? codigo) => codigo switch
    {
        "pagada" => EstadoVenta.Pagada,
        "pago_parcial" => EstadoVenta.PagoParcial,
        "anulada" => EstadoVenta.Anulada,
        _ => EstadoVenta.PendientePago,
    };

    private static bool SinReferencia(string? referencia) => string.IsNullOrWhiteSpace(referencia) || referencia == "Sin referencia";

    private static int? LeerId(string? id) => int.TryParse(id, NumberStyles.None, CultureInfo.InvariantCulture, out var n) ? n : null;

    private static string? Texto(string? valor) => string.IsNullOrWhiteSpace(valor) ? null : valor.Trim();
}
