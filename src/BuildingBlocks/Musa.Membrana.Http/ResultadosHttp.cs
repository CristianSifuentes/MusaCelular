using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Musa.SharedKernel;

namespace Musa.Membrana.Http;

/// Sistema inmune del organismo: traduce cualquier Error a ProblemDetails (idea de EasyPOS y jasontaylor).
public static class ResultadosHttp
{
    public static IResult Problema(Error error) => Results.Problem(
        statusCode: Estado(error.Tipo),
        title: error.Codigo,
        detail: error.Descripcion);

    public static int Estado(TipoError tipo) => tipo switch
    {
        TipoError.Validacion => StatusCodes.Status400BadRequest,
        TipoError.NoEncontrado => StatusCodes.Status404NotFound,
        TipoError.Conflicto => StatusCodes.Status409Conflict,
        _ => StatusCodes.Status500InternalServerError
    };

    /// <summary>Result&lt;T&gt; → 200 con el valor, o el problema. Un solo lugar decide cómo se ve un error en HTTP.</summary>
    public static IResult Ok<T>(Result<T> r) => r.EsExito ? Results.Ok(r.Valor) : Problema(r.Error!);

    // ── Resultados TIPADOS (lección 23): la firma dice exactamente qué puede salir, el compilador lo verifica y OpenAPI lo
    //    deduce solo (200 con T, o un problema), sin .Produces<T>() escritos a mano que se puedan desincronizar del código.

    /// <summary>Result&lt;T&gt; → 200 con el valor, o ProblemDetails.</summary>
    public static Results<Ok<T>, ProblemHttpResult> Tipado<T>(Result<T> r) => r.EsExito ? TypedResults.Ok(r.Valor) : ProblemaTipado(r.Error!);

    /// <summary>Result&lt;T&gt; → 201 Created con Location, o ProblemDetails.</summary>
    public static Results<Created<T>, ProblemHttpResult> Creado<T>(Result<T> r, Func<T, string> ubicacion) =>
        r.EsExito ? TypedResults.Created(ubicacion(r.Valor), r.Valor) : ProblemaTipado(r.Error!);

    public static ProblemHttpResult ProblemaTipado(Error error) =>
        TypedResults.Problem(statusCode: Estado(error.Tipo), title: error.Codigo, detail: error.Descripcion);
}
