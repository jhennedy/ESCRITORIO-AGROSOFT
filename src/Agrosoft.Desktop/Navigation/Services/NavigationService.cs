using Agrosoft.Desktop.Navigation.Models;
using Agrosoft.Desktop.Shared.ViewModels;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Agrosoft.Desktop.Navigation.Services;

/// <summary>Implementación de la navegación con una pila de historial (página + parámetro).</summary>
public sealed partial class NavigationService(IPageFactory pageFactory) : ObservableObject, INavigationService
{
    private readonly Stack<(PageKey Pagina, object? Parametro)> _historial = new();
    private object? _parametroActual;

    [ObservableProperty]
    public partial PageKey? PaginaActual { get; private set; }

    [ObservableProperty]
    public partial PageViewModel? VistaActual { get; private set; }

    public bool PuedeVolver => _historial.Count > 0;

    public event EventHandler? Navegado;

    public void NavegarA(PageKey pagina, object? parametro = null)
    {
        if (PaginaActual == pagina && Equals(_parametroActual, parametro))
        {
            return;
        }

        if (VistaActual is IProtegeSalida { TieneCambiosSinGuardar: true } protegida)
        {
            protegida.ConfirmarSalida(() => NavegarSinConfirmar(pagina, parametro));
            return;
        }

        NavegarSinConfirmar(pagina, parametro);
    }

    private void NavegarSinConfirmar(PageKey pagina, object? parametro)
    {
        if (PaginaActual is { } anterior)
        {
            _historial.Push((anterior, _parametroActual));
        }

        Mostrar(pagina, parametro);
    }

    public void Volver()
    {
        if (VistaActual is IProtegeSalida { TieneCambiosSinGuardar: true } protegida)
        {
            protegida.ConfirmarSalida(VolverSinConfirmar);
            return;
        }

        VolverSinConfirmar();
    }

    private void VolverSinConfirmar()
    {
        if (_historial.TryPop(out var anterior))
        {
            Mostrar(anterior.Pagina, anterior.Parametro);
        }
    }

    public void Reiniciar()
    {
        _historial.Clear();
        LiberarVistaActual();
        VistaActual = null;
        PaginaActual = null;
        _parametroActual = null;
        OnPropertyChanged(nameof(PuedeVolver));
    }

    private void Mostrar(PageKey pagina, object? parametro)
    {
        var nuevaVista = pageFactory.Crear(pagina, parametro);
        LiberarVistaActual();
        _parametroActual = parametro;
        PaginaActual = pagina;
        VistaActual = nuevaVista;
        OnPropertyChanged(nameof(PuedeVolver));
        Navegado?.Invoke(this, EventArgs.Empty);

        // Carga en segundo plano con indicador de carga; los fallos de datos quedan en VistaActual.ErrorCarga.
        _ = nuevaVista.EjecutarCargaAsync();
    }

    private void LiberarVistaActual()
    {
        if (VistaActual is IDisposable desechable)
        {
            desechable.Dispose();
        }
    }
}
