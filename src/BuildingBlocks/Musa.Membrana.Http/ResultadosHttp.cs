using Microsoft.AspNetCore.Http;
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
}
