using System.ComponentModel.DataAnnotations;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Musa.Membrana.Http;

/// <summary>Un sistema autorizado a llamar operaciones de máquina: su nombre (para los logs) y su clave.</summary>
public sealed class SistemaConClave
{
    [Required] public string Sistema { get; set; } = "";
    [Required, MinLength(24)] public string Clave { get; set; } = "";
}

/// <summary>
/// API Key (lección 14 del curso de Web API): identifica a un SISTEMA, no a una persona. Sirve para máquina a máquina (un job
/// nocturno que purga cancelados) y para cortar el tráfico anónimo; no reemplaza la autenticación de usuarios (JWT).
///
/// Varias claves a la vez: rotar una clave comprometida es agregar la nueva, desplegar el cliente y quitar la vieja, sin
/// cortar el servicio. Sin claves configuradas, las operaciones protegidas quedan CERRADAS (401 siempre).
/// Las claves vienen de la configuración (user-secrets, variables de entorno), nunca del código.
/// </summary>
public sealed class ApiKeysOpciones
{
    public const string Seccion = "Musa:ApiKeys";
    public List<SistemaConClave> Sistemas { get; set; } = [];
}

public sealed class RequiereApiKeyFilter(IOptionsMonitor<ApiKeysOpciones> opciones, ILogger<RequiereApiKeyFilter> log) : IEndpointFilter
{
    public const string Encabezado = "X-Api-Key";

    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext ctx, EndpointFilterDelegate siguiente)
    {
        var enviada = ctx.HttpContext.Request.Headers[Encabezado].ToString();
        if (enviada.Length == 0)
            return Results.Problem(statusCode: 401, title: "ApiKey.Falta", detail: $"Esta operación es para sistemas: manda la cabecera {Encabezado}.");

        // FixedTimeEquals: comparar con == corta en el primer carácter distinto, y el tiempo de respuesta delata la clave.
        var bytes = Encoding.UTF8.GetBytes(enviada);
        var sistema = opciones.CurrentValue.Sistemas.FirstOrDefault(s => CryptographicOperations.FixedTimeEquals(bytes, Encoding.UTF8.GetBytes(s.Clave)));
        if (sistema is null)
        {
            log.LogWarning("API key rechazada en {Ruta}", ctx.HttpContext.Request.Path);   // nunca se registra la clave
            return Results.Problem(statusCode: 401, title: "ApiKey.Invalida", detail: "La API key no es válida.");
        }
        using (log.BeginScope(new Dictionary<string, object> { ["Sistema"] = sistema.Sistema }))
            return await siguiente(ctx);
    }
}

/// <summary>Marca de un endpoint que exige API key: la lee la documentación OpenAPI.</summary>
public sealed record ConApiKey;

public static class ApiKeyExtensions
{
    public static IServiceCollection AddApiKeys(this IServiceCollection services, IConfiguration configuracion)
    {
        services.AddOptions<ApiKeysOpciones>()
                .Bind(configuracion.GetSection(ApiKeysOpciones.Seccion))
                .Validate(o => o.Sistemas.All(s => s.Sistema.Length > 0 && s.Clave.Length >= 24), "Cada sistema de Musa:ApiKeys necesita un nombre y una clave de 24 caracteres o más.")
                .ValidateOnStart();
        return services;
    }

    public static TBuilder RequiereApiKey<TBuilder>(this TBuilder endpoint) where TBuilder : IEndpointConventionBuilder =>
        endpoint.AddEndpointFilter<TBuilder, RequiereApiKeyFilter>().WithMetadata(new ConApiKey());
}
