using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Agrosoft.Desktop.Modules.Auth.ViewModels;

namespace Agrosoft.Desktop.Modules.Auth.Views;

/// <summary>
/// Vista de acceso. La lógica está en LoginViewModel; aquí solo se mueve el foco entre las casillas del código de
/// verificación (como codeInputRefs del prototipo) y se refresca cada segundo la cuenta regresiva del código.
/// </summary>
public partial class LoginView : UserControl
{
    private readonly DispatcherTimer _temporizador = new() { Interval = TimeSpan.FromSeconds(1) };

    public LoginView()
    {
        InitializeComponent();
        _temporizador.Tick += (_, _) =>
        {
            if (DataContext is LoginViewModel { EsVerificar: true } vm)
            {
                vm.ActualizarCuentaRegresiva();
            }
        };
        Loaded += (_, _) => _temporizador.Start();
        Unloaded += (_, _) => _temporizador.Stop();
    }

    /// <summary>Lo escrito o pegado se reparte desde la casilla actual y el foco pasa a la siguiente vacía.</summary>
    private void AlCambiarCasilla(object sender, TextChangedEventArgs e)
    {
        if (sender is not TextBox { DataContext: CaracterCodigo caracter } casilla || DataContext is not LoginViewModel vm
            || casilla.Text == caracter.Valor)
        {
            return;
        }

        var foco = vm.EscribirCodigo(caracter.Indice, casilla.Text);
        casilla.Text = caracter.Valor;
        Enfocar(casilla, foco);
    }

    /// <summary>Retroceso en una casilla vacía vuelve a la anterior (handleCodeKeyDown).</summary>
    private void AlPulsarTeclaCasilla(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Back && sender is TextBox { DataContext: CaracterCodigo caracter } casilla && caracter.Valor.Length == 0 && caracter.Indice > 0)
        {
            Enfocar(casilla, caracter.Indice - 1);
        }
    }

    private void AlEnfocarCasilla(object sender, KeyboardFocusChangedEventArgs e)
    {
        if (sender is TextBox casilla)
        {
            casilla.SelectAll();
        }
    }

    /// <summary>Enfoca la casilla indicada del mismo grupo (verificación del registro o recuperación).</summary>
    private static void Enfocar(TextBox origen, int indice)
    {
        DependencyObject? nodo = origen;
        while (nodo is not null and not ItemsControl)
        {
            nodo = VisualTreeHelper.GetParent(nodo);
        }

        if (nodo is ItemsControl casillas
            && casillas.ItemContainerGenerator.ContainerFromIndex(indice) is DependencyObject contenedor
            && BuscarTextBox(contenedor) is { } casilla)
        {
            casilla.Focus();
        }
    }

    private static TextBox? BuscarTextBox(DependencyObject raiz)
    {
        if (raiz is TextBox texto)
        {
            return texto;
        }

        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(raiz); i++)
        {
            if (BuscarTextBox(VisualTreeHelper.GetChild(raiz, i)) is { } encontrado)
            {
                return encontrado;
            }
        }

        return null;
    }
}
