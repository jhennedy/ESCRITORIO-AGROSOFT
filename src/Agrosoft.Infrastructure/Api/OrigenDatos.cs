using Agrosoft.Core.Common;
using Agrosoft.Infrastructure.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Agrosoft.Infrastructure.Api;

/// <summary>Qué servicios de datos entregan datos reales (API) y cuáles de demostración.</summary>
public sealed class OrigenDatos(bool modoApi, IEnumerable<Type> serviciosDeDatos, IEnumerable<Type> serviciosReales) : IOrigenDatos
{
    private readonly HashSet<Type> _datos = [.. serviciosDeDatos];
    private readonly HashSet<Type> _reales = [.. serviciosReales];

    public bool ModoApi { get; } = modoApi;

    /// <summary>Solo responde true para servicios de datos conocidos; cualquier otro tipo (diálogos, navegación…) no aplica.</summary>
    public bool EsSimulado(Type servicio) => _datos.Contains(servicio) && !(ModoApi && _reales.Contains(servicio));
}

/// <summary>
/// Registra cada servicio de datos con su implementación según <see cref="ModoDatos"/> y anota su origen.
/// Conectar un módulo a la API = cambiar su <see cref="Simulado{TServicio, TDemo}"/> por <see cref="Conectado{TServicio, TDemo, TApi}"/>.
/// </summary>
public sealed class RegistroOrigenDatos(IServiceCollection services, ModoDatos modo)
{
    private readonly List<Type> _datos = [];
    private readonly List<Type> _reales = [];

    /// <summary>Módulo aún sin implementación real: siempre datos de demostración.</summary>
    public void Simulado<TServicio, TDemo>()
        where TServicio : class
        where TDemo : class, TServicio
    {
        services.AddSingleton<TServicio, TDemo>();
        _datos.Add(typeof(TServicio));
    }

    /// <inheritdoc cref="Simulado{TServicio, TDemo}"/>
    public void Simulado<TServicio>(Func<IServiceProvider, TServicio> fabrica)
        where TServicio : class
    {
        services.AddSingleton(fabrica);
        _datos.Add(typeof(TServicio));
    }

    /// <summary>Módulo conectado: en modo API usa <typeparamref name="TApi"/>; en modo simulado, <typeparamref name="TDemo"/>.</summary>
    public void Conectado<TServicio, TDemo, TApi>()
        where TServicio : class
        where TDemo : class, TServicio
        where TApi : class, TServicio
    {
        _datos.Add(typeof(TServicio));
        if (modo == ModoDatos.Api)
        {
            services.AddSingleton<TServicio, TApi>();
            _reales.Add(typeof(TServicio));
        }
        else
        {
            services.AddSingleton<TServicio, TDemo>();
        }
    }

    /// <inheritdoc cref="Conectado{TServicio, TDemo, TApi}"/>
    public void Conectado<TServicio, TApi>(Func<IServiceProvider, TServicio> fabricaSimulada)
        where TServicio : class
        where TApi : class, TServicio
    {
        _datos.Add(typeof(TServicio));
        if (modo == ModoDatos.Api)
        {
            services.AddSingleton<TServicio, TApi>();
            _reales.Add(typeof(TServicio));
        }
        else
        {
            services.AddSingleton(fabricaSimulada);
        }
    }

    public OrigenDatos Construir() => new(modo == ModoDatos.Api, _datos, _reales);
}
