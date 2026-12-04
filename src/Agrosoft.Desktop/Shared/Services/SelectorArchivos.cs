using Microsoft.Win32;

namespace Agrosoft.Desktop.Shared.Services;

/// <summary>Cuadros de diálogo del sistema para elegir o guardar archivos (input type="file" del prototipo).</summary>
public interface ISelectorArchivos
{
    /// <summary>Ruta de la imagen JPG o PNG elegida, o null si el usuario cancela.</summary>
    string? SeleccionarImagen();

    /// <summary>Ruta donde guardar un archivo, o null si el usuario cancela.</summary>
    string? GuardarComo(string nombreSugerido, string filtro);
}

public sealed class SelectorArchivos : ISelectorArchivos
{
    public string? SeleccionarImagen()
    {
        var dialogo = new OpenFileDialog
        {
            Title = "Seleccionar imagen",
            Filter = "Imágenes JPG o PNG|*.jpg;*.jpeg;*.png",
            CheckFileExists = true,
        };
        return dialogo.ShowDialog() == true ? dialogo.FileName : null;
    }

    public string? GuardarComo(string nombreSugerido, string filtro)
    {
        var dialogo = new SaveFileDialog { FileName = nombreSugerido, Filter = filtro };
        return dialogo.ShowDialog() == true ? dialogo.FileName : null;
    }
}
