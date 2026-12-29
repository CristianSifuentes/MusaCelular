using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Http.Features;

namespace Musa.Api;

/// <summary>
/// ProblemDetails completo según RFC 9457 (lección 17 del curso de Web API; reemplaza a la RFC 7807). Todo error del organismo,
/// salga de un Result, del sistema inmune o del rate limiting, pasa por aquí antes de escribirse:
///   · type: la explicación del código en docs/errores.md (antes, el enlace genérico a la RFC del estado HTTP).
///   · instance: la ruta de la petición que falló.
///   · codigo: el código de negocio (Obra.StockInsuficiente) como extensión, para que el cliente decida sin leer textos.
///   · correlacionId: el rastro de la lección 7, para cruzarlo con los logs.
/// </summary>
internal static partial class ProblemasRfc9457
{
    public const string DocumentacionPorDefecto = "https://github.com/CristianSifuentes/MusaCelular/blob/main/docs/errores.md";

    [GeneratedRegex(@"^[A-Z][A-Za-z]+\.[A-Za-z]+$")]
    private static partial Regex CodigoDeNegocio();

    public static void Completar(ProblemDetailsContext ctx, string documentacion)
    {
        var problema = ctx.ProblemDetails;
        if (problema.Title is { } titulo && CodigoDeNegocio().IsMatch(titulo))
        {
            problema.Type = $"{documentacion}#{titulo.ToLowerInvariant()}";
            problema.Extensions["codigo"] = titulo;
        }
        problema.Instance ??= ctx.HttpContext.Request.Path;
        if (ctx.HttpContext.Items[RastroMiddleware.Clave] is string id) problema.Extensions["correlacionId"] = id;
    }
}
