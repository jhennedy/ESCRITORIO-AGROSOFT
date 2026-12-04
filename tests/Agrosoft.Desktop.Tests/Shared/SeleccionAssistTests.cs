using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using Agrosoft.Desktop.Shared.Controls;
using CommunityToolkit.Mvvm.Input;

namespace Agrosoft.Desktop.Tests.Shared;

public sealed class SeleccionAssistTests
{
    /// <summary>Ejecuta la prueba en un hilo STA, como exige WPF.</summary>
    private static void EnSta(Action accion)
    {
        Exception? error = null;
        var hilo = new Thread(() =>
        {
            try { accion(); }
            catch (Exception ex) { error = ex; }
        });
        hilo.SetApartmentState(ApartmentState.STA);
        hilo.Start();
        hilo.Join();
        if (error is not null)
        {
            throw new Xunit.Sdk.XunitException($"Falló en el hilo STA: {error}");
        }
    }

    [Fact]
    public void SeleccionarPorAutomatizacion_EjecutaElComandoDeLaOpcion() => EnSta(() =>
    {
        string? elegido = null;
        var opcion = new RadioButton { Command = new RelayCommand<string>(v => elegido = v), CommandParameter = "Salida" };
        SeleccionAssist.SetEjecutarAlMarcar(opcion, true);

        // Lo que hace un lector de pantalla o la automatización: SelectionItemPattern.Select, sin clic.
        var patron = (ISelectionItemProvider)new RadioButtonAutomationPeer(opcion).GetPattern(PatternInterface.SelectionItem);
        patron.Select();

        Assert.Equal("Salida", elegido);
    });

    [Fact]
    public void SinLaPropiedad_MarcarNoEjecutaElComando() => EnSta(() =>
    {
        var ejecutado = false;
        var opcion = new RadioButton { Command = new RelayCommand(() => ejecutado = true) };

        opcion.IsChecked = true;

        Assert.False(ejecutado);
    });
}
