using Agrosoft.Desktop.Navigation.Models;

namespace Agrosoft.Desktop.Modules.Dashboard.ViewModels.Shared;

/// <summary>
/// Tarjeta de indicador (KpiCard "plain" de Dashboard.tsx) que navega a un módulo.
/// La usan los Dashboards del encargado técnico y del aprendiz.
/// </summary>
public sealed record KpiItem(string Etiqueta, string Valor, string IconoKey, PageKey Destino);
