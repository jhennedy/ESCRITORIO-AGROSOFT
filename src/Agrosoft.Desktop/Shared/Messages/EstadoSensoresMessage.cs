namespace Agrosoft.Desktop.Shared.Messages;

/// <summary>
/// Lo envía el Dashboard del administrador al cargar el panel de sensores, para que la barra superior muestre el estado
/// real («En línea · 12 de 12 sensores · 02:17:12 a. m.») en lugar de «Conectando... / Sin lecturas aún».
/// </summary>
public sealed record EstadoSensoresMessage(string Titulo, string Detalle, bool EnLinea);
