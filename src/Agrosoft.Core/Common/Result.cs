namespace Agrosoft.Core.Common;

/// <summary>
/// Resultado de una operación que puede fallar de forma esperada (sin usar excepciones para el flujo).
/// </summary>
public sealed class Result<T>
{
    private Result(T? valor, Error? error)
    {
        Valor = valor;
        Error = error;
    }

    public T? Valor { get; }

    public Error? Error { get; }

    public bool EsExitoso => Error is null;

    public static Result<T> Exito(T valor) => new(valor, null);

    public static Result<T> Fallo(Error error)
    {
        ArgumentNullException.ThrowIfNull(error);
        return new(default, error);
    }
}
