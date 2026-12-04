namespace Agrosoft.Core.Common;

/// <summary>Error esperado con un código estable y un mensaje listo para mostrar al usuario.</summary>
public sealed record Error(string Codigo, string Mensaje);
