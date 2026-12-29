using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;

namespace Musa.Membrana.Http;

/// <summary>
/// Evolucionar una ruta SIN romper a nadie (lección 21 del curso de Web API: «evita los breaking changes»). La ruta vieja sigue
/// funcionando, pero cada respuesta avisa que hay otra:
///   · Deprecation: @&lt;fecha unix&gt; (RFC 9745): desde cuándo está obsoleta.
///   · Link: &lt;sucesora&gt;; rel="successor-version": cuál usar.
/// Además, [Obsolete] en los metadatos hace que el documento OpenAPI la marque deprecated. Cuando ningún cliente la use
/// (el log de la advertencia lo dice), se borra. Es el ritual expandir → migrar → contraer.
/// </summary>
public static class Obsolescencia
{
    public static TBuilder ObsoletaDesde<TBuilder>(this TBuilder endpoint, DateOnly desde, string sucesora) where TBuilder : IEndpointConventionBuilder
    {
        var marca = $"@{new DateTimeOffset(desde.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero).ToUnixTimeSeconds()}";
        return endpoint
            .WithMetadata(new ObsoleteAttribute($"Usa {sucesora}."))
            .AddEndpointFilter(async (ctx, siguiente) =>
            {
                ctx.HttpContext.Response.Headers["Deprecation"] = marca;
                ctx.HttpContext.Response.Headers.Link = $"<{sucesora}>; rel=\"successor-version\"";
                return await siguiente(ctx);
            });
    }
}
