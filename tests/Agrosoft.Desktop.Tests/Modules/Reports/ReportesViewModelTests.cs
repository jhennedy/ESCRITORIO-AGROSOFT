using Agrosoft.Core.Reports;
using Agrosoft.Desktop.Modules.Reports.ViewModels;
using Agrosoft.Desktop.Shared.Services;
using Agrosoft.Infrastructure.Reports;

namespace Agrosoft.Desktop.Tests.Modules.Reports;

/// <summary>Reportes (Reportes.tsx).</summary>
public class ReportesViewModelTests
{
    private static async Task<(ReportesViewModel Pagina, DialogService Dialogos)> CrearAsync()
    {
        var dialogos = new DialogService();
        var pagina = new ReportesViewModel(new DemoReportesService { Retardo = TimeSpan.Zero }, dialogos);
        await pagina.CargarAsync();
        return (pagina, dialogos);
    }

    [Fact]
    public async Task PorDefecto_MuestraElReporteDeVentas()
    {
        var (pagina, _) = await CrearAsync();

        Assert.False(pagina.Cargando);
        var contenido = Assert.IsType<ContenidoReporte>(pagina.Contenido);
        Assert.Equal("Rendimiento de ventas de cosechas", contenido.Definicion.Titulo);
        Assert.Equal("Todas las unidades productivas · Del 01/10/2026 al 08/11/2026", contenido.Encabezado);
        Assert.Equal(5, contenido.Definicion.Indicadores.Count);
        Assert.Equal(("CULTIVO", false, "MARGEN", true), (contenido.Encabezados[0].Texto, contenido.Encabezados[0].EsNumero, contenido.Encabezados[^1].Texto, contenido.Encabezados[^1].EsNumero));
        var total = contenido.Filas[^1].Celdas;
        Assert.True(total[0].EsTotal);
        Assert.True(total[5].Destacada && total[6].Destacada);
        Assert.Equal("Descargar PDF", pagina.TextoDescargar);
        Assert.True(pagina.AbrirPdfCommand.CanExecute(null));
    }

    [Fact]
    public async Task FechasInvalidas_MuestranErrorYDeshabilitanElPdf()
    {
        var (pagina, _) = await CrearAsync();

        pagina.Inicio = new DateTime(2026, 12, 1);
        await pagina.ActualizarAsync();

        Assert.Equal("Debe ser anterior a la fecha final.", pagina.ErrorInicio);
        Assert.Equal("Debe ser posterior a la fecha inicial.", pagina.ErrorFin);
        Assert.True(pagina.SinDatos);
        Assert.False(pagina.AbrirPdfCommand.CanExecute(null));
    }

    [Fact]
    public async Task PeriodoSinDatos_MuestraElEstadoVacio()
    {
        var (pagina, _) = await CrearAsync();

        pagina.Inicio = new DateTime(2026, 1, 1);
        pagina.Fin = new DateTime(2026, 2, 1);
        await pagina.ActualizarAsync();

        Assert.Null(pagina.ErrorInicio);
        Assert.True(pagina.SinDatos);
    }

    [Fact]
    public async Task Inventario_PdfDeDosPaginasConInsignias()
    {
        VistaPdfViewModel.RetardoDescarga = TimeSpan.Zero;
        var (pagina, dialogos) = await CrearAsync();
        pagina.ElegirTipoCommand.Execute(TipoReporte.Inventario);
        await pagina.ActualizarAsync();

        Assert.Equal(TonoReporte.Advertencia, pagina.Contenido!.Filas[2].Celdas[^1].Tono);
        pagina.AbrirPdfCommand.Execute(null);
        var pdf = Assert.IsType<VistaPdfViewModel>(dialogos.Actual);
        Assert.True(pdf.PantallaCompleta);
        Assert.Equal(("Página 1 de 2", 3), (pdf.TextoPagina, pdf.ContenidoPagina.Filas.Count));
        Assert.False(pdf.PaginaAnteriorCommand.CanExecute(null));

        pdf.PaginaSiguienteCommand.Execute(null);
        Assert.Equal("Guantes de nitrilo", pdf.ContenidoPagina.Filas[^1].Celdas[0].Texto);

        await pdf.DescargarCommand.ExecuteAsync(null);
        Assert.Equal("PDF descargado ✓", pdf.TextoDescarga);
    }

    [Fact]
    public async Task VistaPrevia_SeActualizaConLosFiltrosYElPdfUsaModoImpresion()
    {
        var (pagina, dialogos) = await CrearAsync();

        pagina.ElegirTipoCommand.Execute(TipoReporte.Produccion);
        pagina.Unidad = "Pancoger";
        await pagina.ActualizarAsync();
        var contenido = Assert.IsType<ContenidoReporte>(pagina.Contenido);
        Assert.Equal("Rendimiento de producción", contenido.Definicion.Titulo);
        Assert.StartsWith("Pancoger · Del 01/10/2026", contenido.Encabezado);
        Assert.False(contenido.Impresion);

        // La hoja del PDF usa el modo impresión (tabla compacta de .is-print) sin cambiar la vista previa.
        pagina.AbrirPdfCommand.Execute(null);
        var pdf = Assert.IsType<VistaPdfViewModel>(dialogos.Actual);
        Assert.True(pdf.ContenidoPagina.Impresion);
        Assert.Equal(contenido.Filas.Count, pdf.ContenidoPagina.Filas.Count);
        Assert.False(pagina.Contenido!.Impresion);
    }

    [Fact]
    public async Task Las_unidades_se_cargan_del_servicio()
    {
        var (pagina, _) = await CrearAsync();

        Assert.Equal(["todas", "Hortalizas", "Pancoger", "Vivero Agrosoft"], pagina.Unidades.Select(u => u.Key));
    }
}
