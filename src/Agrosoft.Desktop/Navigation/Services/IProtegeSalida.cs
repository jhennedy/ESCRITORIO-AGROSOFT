namespace Agrosoft.Desktop.Navigation.Services;

/// <summary>
/// Página con cambios que se pierden al salir (Mi Perfil). Antes de cambiar de página la navegación le pide
/// confirmación; la página muestra su aviso y, si el usuario acepta, ejecuta <c>continuar</c>.
/// </summary>
public interface IProtegeSalida
{
    bool TieneCambiosSinGuardar { get; }

    void ConfirmarSalida(Action continuar);
}
