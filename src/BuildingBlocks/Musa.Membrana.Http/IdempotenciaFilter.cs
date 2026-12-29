using System.Runtime.CompilerServices;
using System.Text.Json;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Http.Json;
using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.Options;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace Musa.Membrana.Http;

/// <summary>
/// FILTRO de endpoint (lección 7): lo que vale para UN endpoint y necesita ver su resultado. Un middleware no sirve aquí:
/// corre antes del endpoint y no sabe qué devolvió.
///
/// Idempotency-Key en POST /api/pedidos: el cliente manda una clave única por intención de compra. Si la red corta la
/// respuesta y el cliente reintenta con la MISMA clave, recibe la MISMA respuesta y el pedido no se crea dos veces (el
/// stock no se descuenta dos veces). Con muchos clientes y reintentos automáticos, esto es lo que hace seguro escalar.
///
/// La respuesta se guarda en HybridCache 24 h. GetOrCreateAsync junta las peticiones simultáneas con la misma clave: si
/// llegan dos a la vez, el handler corre UNA sola vez y las dos reciben su resultado. Con Redis (lección 6), la garantía
/// vale entre instancias.
/// </summary>
public sealed class IdempotenciaFilter(HybridCache cache, IOptions<JsonOptions> json) : IEndpointFilter
{
    public const string Encabezado = "Idempotency-Key";
    private static readonly HybridCacheEntryOptions Opciones = new() { Expiration = TimeSpan.FromHours(24), LocalCacheExpiration = TimeSpan.FromHours(24) };

    public sealed record RespuestaGuardada(int Estado, string? Ubicacion, string Cuerpo);

    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext ctx, EndpointFilterDelegate siguiente)
    {
        var clave = ctx.HttpContext.Request.Headers[Encabezado].ToString();
        if (clave.Length == 0) return await siguiente(ctx);                  // sin clave: como siempre (compatible hacia atrás)
        if (clave.Length > 100)
            return Results.Problem(statusCode: 400, title: "Idempotencia.ClaveInvalida", detail: $"{Encabezado} admite hasta 100 caracteres.");

        var ruta = $"{ctx.HttpContext.Request.Method} {ctx.HttpContext.Request.Path}";
        var ejecutado = new StrongBox<bool>();                                // la fábrica lo marca solo si corrió el handler
        var guardada = await cache.GetOrCreateAsync($"idempotencia:{ruta}:{clave}", (ctx, siguiente, json.Value.SerializerOptions, ejecutado),
            static async (s, _) => { s.ejecutado.Value = true; return Guardar(await s.siguiente(s.ctx), s.SerializerOptions); },
            Opciones, cancellationToken: ctx.HttpContext.RequestAborted);

        ctx.HttpContext.Response.Headers["Idempotency-Replayed"] = ejecutado.Value ? "false" : "true";
        if (guardada.Ubicacion is not null) ctx.HttpContext.Response.Headers.Location = guardada.Ubicacion;
        return Results.Text(guardada.Cuerpo, guardada.Estado >= 400 ? "application/problem+json" : "application/json", statusCode: guardada.Estado);
    }

    private static RespuestaGuardada Guardar(object? resultado, JsonSerializerOptions opciones)
    {
        if (resultado is INestedHttpResult anidado) resultado = anidado.Result;   // Results<Created<T>, ProblemHttpResult> (lección 23)
        var estado = (resultado as IStatusCodeHttpResult)?.StatusCode ?? 200;
        if (estado >= 500) throw new InvalidOperationException("Una falla del servidor no se guarda: el reintento debe volver a intentarlo.");
        var valor = (resultado as IValueHttpResult)?.Value;
        // Created<T> no tiene una interfaz para Location (y T es el DTO de cada endpoint): se lee la propiedad por nombre.
        var ubicacion = resultado is Created c ? c.Location : resultado?.GetType().GetProperty(nameof(Created.Location))?.GetValue(resultado) as string;
        return new RespuestaGuardada(estado, ubicacion, JsonSerializer.Serialize(valor, opciones));
    }
}

/// <summary>Marca de un endpoint idempotente: la lee la documentación OpenAPI para anunciar Idempotency-Key.</summary>
public sealed record Idempotente;

public static class IdempotenciaExtensions
{
    /// <summary>Aplica el filtro y deja la marca en los metadatos del endpoint (una sola línea en cada célula).</summary>
    public static TBuilder ConIdempotencia<TBuilder>(this TBuilder endpoint) where TBuilder : IEndpointConventionBuilder =>
        endpoint.AddEndpointFilter<TBuilder, IdempotenciaFilter>().WithMetadata(new Idempotente());
}
