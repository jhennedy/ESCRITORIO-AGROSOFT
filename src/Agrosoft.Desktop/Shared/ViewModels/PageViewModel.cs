using Agrosoft.Core.Common;
using Agrosoft.Desktop.Navigation.Models;
using Agrosoft.Desktop.Navigation.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Agrosoft.Desktop.Shared.ViewModels;

/// <summary>ViewModel de una página que se muestra dentro del Shell.</summary>
public abstract partial class PageViewModel(PageDefinition definicion) : ViewModelBase
{
    public PageDefinition Definicion { get; private set; } = definicion;

    /// <summary>Título de la barra superior (PAGE_LABELS del prototipo).</summary>
    public string Titulo => Definicion.Titulo;

    /// <summary>Página con la que se abrió este ViewModel (un mismo ViewModel puede atender varias, p. ej. Ventas).</summary>
    public PageKey Pagina { get; private set; } = definicion.Clave;

    /// <summary>Parámetro de navegación (identificador del registro mostrado), o null.</summary>
    public object? Parametro { get; private set; }

    /// <summary>true mientras <see cref="CargarAsync"/> está en curso (el Shell muestra la barra de progreso).</summary>
    [ObservableProperty]
    public partial bool EstaCargando { get; protected set; }

    /// <summary>Mensaje comprensible si la carga falló (sin conexión, sin permiso…); null si cargó bien.</summary>
    [ObservableProperty]
    public partial string? ErrorCarga { get; private set; }

    /// <summary>La invoca <see cref="PageFactory"/> justo después de crear la página.</summary>
    public void Inicializar(PageKey pagina, object? parametro)
    {
        Pagina = pagina;
        Definicion = PageCatalog.Obtener(pagina);
        Parametro = parametro;
        OnPropertyChanged(nameof(Titulo));
        OnPropertyChanged(nameof(Pagina));
    }

    /// <summary>
    /// Carga los datos de la página. La navegación la invoca (mediante <see cref="EjecutarCargaAsync"/>) justo después
    /// de mostrarla. Los fallos de datos (<see cref="ServicioDatosException"/>) no hace falta capturarlos aquí.
    /// </summary>
    public virtual Task CargarAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

    /// <summary>
    /// Ejecuta <see cref="CargarAsync"/> con indicador de carga y convierte los fallos de datos en
    /// <see cref="ErrorCarga"/>, para que la página nunca muestre datos a medias como si fueran completos.
    /// </summary>
    public async Task EjecutarCargaAsync(CancellationToken cancellationToken = default)
    {
        ErrorCarga = null;
        EstaCargando = true;
        try
        {
            await CargarAsync(cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // La página se cerró antes de terminar de cargar.
        }
        catch (ServicioDatosException ex)
        {
            ErrorCarga = ex.Message;
        }
        finally
        {
            EstaCargando = false;
        }
    }

    [RelayCommand]
    private Task ReintentarCargaAsync() => EjecutarCargaAsync();
}
