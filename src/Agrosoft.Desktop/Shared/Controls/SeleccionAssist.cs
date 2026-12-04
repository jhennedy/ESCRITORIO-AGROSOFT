using System.Windows;
using System.Windows.Controls.Primitives;

namespace Agrosoft.Desktop.Shared.Controls;

/// <summary>
/// Para opciones (RadioButton) cuyo estado marcado se enlaza en un solo sentido y que eligen con su Command: ejecuta
/// el Command también cuando la opción se marca sin un clic (lector de pantalla o automatización de la interfaz, que
/// usan SelectionItemPattern.Select). Sin esto la opción se ve marcada pero el ViewModel conserva la anterior; así
/// se registró una salida de inventario como entrada.
/// </summary>
/// <remarks>Solo para comandos que asignan un valor: con un clic el Command se ejecuta dos veces con el mismo parámetro.
/// No usar en pestañas que navegan.</remarks>
public static class SeleccionAssist
{
    public static readonly DependencyProperty EjecutarAlMarcarProperty = DependencyProperty.RegisterAttached(
        "EjecutarAlMarcar", typeof(bool), typeof(SeleccionAssist), new PropertyMetadata(false, AlCambiar));

    public static bool GetEjecutarAlMarcar(DependencyObject element) => (bool)element.GetValue(EjecutarAlMarcarProperty);

    public static void SetEjecutarAlMarcar(DependencyObject element, bool value) => element.SetValue(EjecutarAlMarcarProperty, value);

    private static void AlCambiar(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is ToggleButton boton)
        {
            boton.Checked -= AlMarcar;
            if ((bool)e.NewValue)
            {
                boton.Checked += AlMarcar;
            }
        }
    }

    internal static void AlMarcar(object sender, RoutedEventArgs e)
    {
        if (sender is ButtonBase { Command: { } comando } boton && comando.CanExecute(boton.CommandParameter))
        {
            comando.Execute(boton.CommandParameter);
        }
    }
}
