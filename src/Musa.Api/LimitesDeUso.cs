using System.Globalization;
using System.Net;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;

namespace Musa.Api;

/// <summary>
/// Rate limiting (lección 15 del curso de Web API): uso justo de lo caro. No es autorización: es que una sola persona (o un
/// script en un bucle) no pueda tumbar el organismo para los demás. Cada política según el tipo de carga:
///   · Dynabook: TOKEN BUCKET por IP. Permite ráfagas (abrir varios ejercicios seguidos) pero no un bombardeo sostenido.
///   · Experimentos: CONCURRENCIA global de 1. El de concurrencia lanza 20 compradores contra la base; dos a la vez no
///     enseñan nada y duplican la carga.
/// La partición es la IP de la conexión, no una cabecera que el cliente elige (la trampa de la lección: se falsea). Detrás
/// de un proxy, la IP real llega con UseForwardedHeaders configurado para ESE proxy.
/// </summary>
/// <summary>Los números de cada política, en Musa:Limites (se ajustan por entorno sin tocar el código).</summary>
internal sealed class LimitesOpciones
{
    public const string Seccion = "Musa:Limites";
    [System.ComponentModel.DataAnnotations.Range(1, 10_000)] public int DynabookRafaga { get; set; } = 20;
    [System.ComponentModel.DataAnnotations.Range(1, 10_000)] public int DynabookPorPeriodo { get; set; } = 10;
    [System.ComponentModel.DataAnnotations.Range(1, 86_400)] public int DynabookPeriodoSegundos { get; set; } = 10;
    [System.ComponentModel.DataAnnotations.Range(1, 100)] public int ExperimentosSimultaneos { get; set; } = 1;
}

internal static class LimitesDeUso
{
    public const string Dynabook = "dynabook";
    public const string Experimentos = "experimentos";

    public static IServiceCollection AddLimitesDeUso(this IServiceCollection services, IConfiguration configuracion)
    {
        services.AddOptions<LimitesOpciones>().Bind(configuracion.GetSection(LimitesOpciones.Seccion)).ValidateDataAnnotations().ValidateOnStart();
        services.AddRateLimiter(_ => { });
        // Las políticas se arman con las opciones ya validadas: Configure<IOptions<…>> las inyecta al construir RateLimiterOptions.
        services.AddOptions<RateLimiterOptions>().Configure<Microsoft.Extensions.Options.IOptions<LimitesOpciones>>((o, limites) =>
        {
            var l = limites.Value;
            o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            o.AddPolicy(Dynabook, http => RateLimitPartition.GetTokenBucketLimiter(
                http.Connection.RemoteIpAddress?.ToString() ?? IPAddress.None.ToString(),
                _ => new TokenBucketRateLimiterOptions
                {
                    TokenLimit = l.DynabookRafaga,                    // la ráfaga
                    TokensPerPeriod = l.DynabookPorPeriodo,           // y luego, cuánto se recupera por periodo
                    ReplenishmentPeriod = TimeSpan.FromSeconds(l.DynabookPeriodoSegundos),
                    QueueLimit = 0,                                   // sin cola: se avisa ya, no se hace esperar
                }));
            o.AddConcurrencyLimiter(Experimentos, c => { c.PermitLimit = l.ExperimentosSimultaneos; c.QueueLimit = 0; });
            o.OnRejected = async (ctx, ct) =>
            {
                if (ctx.Lease.TryGetMetadata(MetadataName.RetryAfter, out var espera))
                    ctx.HttpContext.Response.Headers.RetryAfter = ((int)Math.Ceiling(espera.TotalSeconds)).ToString(CultureInfo.InvariantCulture);
                await Results.Problem(statusCode: 429, title: "Uso.Limite",
                        detail: "Demasiadas peticiones a una operación costosa. Espera unos segundos (mira Retry-After) y vuelve a intentarlo.")
                    .ExecuteAsync(ctx.HttpContext);                   // await: la lección lo deja sin esperar
            };
        });
        return services;
    }
}
