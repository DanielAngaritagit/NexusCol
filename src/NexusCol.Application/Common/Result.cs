namespace NexusCol.Application.Common;

/// <summary>Resultado de una operación de negocio que puede fallar por reglas de dominio (no por excepciones).</summary>
public class Result
{
    public bool EsExitoso { get; }
    public IReadOnlyList<string> Errores { get; }

    protected Result(bool esExitoso, IReadOnlyList<string> errores)
    {
        EsExitoso = esExitoso;
        Errores = errores;
    }

    public static Result Exito() => new(true, []);
    public static Result Fallo(params string[] errores) => new(false, errores);
    public static Result Fallo(IEnumerable<string> errores) => new(false, errores.ToList());
}

public class Result<T> : Result
{
    public T? Valor { get; }

    private Result(bool esExitoso, T? valor, IReadOnlyList<string> errores) : base(esExitoso, errores)
    {
        Valor = valor;
    }

    public static Result<T> Exito(T valor) => new(true, valor, []);
    public static new Result<T> Fallo(params string[] errores) => new(false, default, errores);
    public static new Result<T> Fallo(IEnumerable<string> errores) => new(false, default, errores.ToList());
}
