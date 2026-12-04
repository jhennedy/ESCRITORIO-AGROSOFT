using System.Collections.ObjectModel;
using System.Globalization;
using Agrosoft.Core.Territory;
using Agrosoft.Desktop.Shared;
using Agrosoft.Desktop.Shared.ViewModels;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Agrosoft.Desktop.Modules.Territory.ViewModels;

/// <summary>
/// Editor de coordenadas del polígono (CoordinateEditor de DetalleUnidad.tsx): puntos P1…Pn en WGS 84,
/// "Agregar punto", eliminar punto (mínimo 3) y medidas calculadas al vuelo (calculatePolygon).
/// </summary>
public sealed partial class EditorCoordenadasViewModel : ViewModelBase
{
    public EditorCoordenadasViewModel(IEnumerable<PuntoGeografico> puntos)
    {
        Puntos = [];
        Reemplazar(puntos.Select(p => (Texto(p.Latitud), Texto(p.Longitud))));
    }

    public ObservableCollection<PuntoEditable> Puntos { get; }

    /// <summary>Se dispara cada vez que cambia un punto o la cantidad de puntos.</summary>
    public event EventHandler? Cambiado;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(AreaM2), nameof(AreaHa))]
    public partial MedidaPoligono Medida { get; private set; } = new(false, 0, new PuntoGeografico(0, 0));

    /// <summary>"Área en m²": entero con separador de miles (ReadonlyMeasures).</summary>
    public string AreaM2 => Math.Round(Medida.AreaM2).ToString("#,##0", FormatoCo.Cultura);

    /// <summary>"Área en ha": hasta 4 decimales.</summary>
    public string AreaHa => FormatoCo.Numero(Medida.AreaHa, 0, 4);

    /// <summary>Coordenadas leídas; un texto vacío o no numérico da NaN y el polígono queda inválido.</summary>
    public IReadOnlyList<PuntoGeografico> Coordenadas =>
        Puntos.Select(p => new PuntoGeografico(Leer(p.Latitud), Leer(p.Longitud))).ToList();

    public void Reemplazar(IEnumerable<(string Latitud, string Longitud)> puntos)
    {
        foreach (var p in Puntos)
        {
            p.PropertyChanged -= AlCambiarPunto;
        }

        Puntos.Clear();
        foreach (var (lat, lng) in puntos)
        {
            Agregar(lat, lng);
        }

        Recalcular();
    }

    [RelayCommand]
    private void AgregarPunto()
    {
        Agregar(string.Empty, string.Empty);
        Recalcular();
    }

    [RelayCommand]
    private void EliminarPunto(PuntoEditable? punto)
    {
        if (punto is null || Puntos.Count <= 3)
        {
            return;
        }

        punto.PropertyChanged -= AlCambiarPunto;
        Puntos.Remove(punto);
        Recalcular();
    }

    private void Agregar(string latitud, string longitud)
    {
        var punto = new PuntoEditable(this) { Latitud = latitud, Longitud = longitud };
        punto.PropertyChanged += AlCambiarPunto;
        Puntos.Add(punto);
    }

    private void AlCambiarPunto(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(PuntoEditable.Latitud) or nameof(PuntoEditable.Longitud))
        {
            Recalcular();
        }
    }

    private void Recalcular()
    {
        for (var i = 0; i < Puntos.Count; i++)
        {
            Puntos[i].Numero = i + 1;
        }

        EliminarPuntoCommand.NotifyCanExecuteChanged();
        foreach (var p in Puntos)
        {
            p.PuedeEliminar = Puntos.Count > 3;
        }

        Medida = CalculoPoligono.Calcular(Coordenadas);
        Cambiado?.Invoke(this, EventArgs.Empty);
    }

    public static string Texto(double valor) => valor.ToString("0.######", CultureInfo.InvariantCulture);

    /// <summary>Acepta punto o coma decimal, como un campo type="number".</summary>
    public static double Leer(string? texto) =>
        double.TryParse(texto?.Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var valor)
            ? valor
            : double.NaN;
}

/// <summary>Fila P{n} del editor de coordenadas.</summary>
public sealed partial class PuntoEditable(EditorCoordenadasViewModel editor) : ObservableObject
{
    public EditorCoordenadasViewModel Editor { get; } = editor;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Etiqueta))]
    public partial int Numero { get; set; }

    public string Etiqueta => $"P{Numero}";

    [ObservableProperty]
    public partial bool PuedeEliminar { get; set; }

    [ObservableProperty]
    public partial string Latitud { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string Longitud { get; set; } = string.Empty;
}
