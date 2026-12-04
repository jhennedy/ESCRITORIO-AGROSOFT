using Agrosoft.Core.Users;

namespace Agrosoft.Core.Dashboard;

/// <summary>Origen de los datos que muestra el Dashboard según el rol del usuario.</summary>
public interface IDashboardService
{
    /// <summary>Panel de sensores del administrador.</summary>
    Task<ResumenSensores> ObtenerResumenSensoresAsync(CancellationToken cancellationToken = default);

    /// <summary>Resumen del encargado técnico.</summary>
    Task<ResumenTecnico> ObtenerResumenTecnicoAsync(Usuario usuario, CancellationToken cancellationToken = default);

    /// <summary>Resumen del aprendiz.</summary>
    Task<ResumenAprendiz> ObtenerResumenAprendizAsync(Usuario usuario, CancellationToken cancellationToken = default);
}
