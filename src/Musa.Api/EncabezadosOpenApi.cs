using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;
using Musa.Membrana.Http;

namespace Musa.Api;

/// <summary>
/// Las cabeceras del contrato, en el documento OpenAPI (lección 13 del curso de Web API). OpenAPI no las deduce: el
/// middleware de rastro y el filtro de idempotencia leen el encabezado a mano, así que el documento no sabía que existían.
///
/// El documento solo DOCUMENTA; quien valida en ejecución es el código (RastroMiddleware, IdempotenciaFilter). Esa es la
/// trampa que advierte la lección: un atributo en Swagger sin un middleware detrás no protege nada.
///   · X-Correlation-Id: opcional en TODA operación, y vuelve en cada respuesta.
///   · Idempotency-Key: opcional, solo en las operaciones marcadas con .ConIdempotencia().
/// </summary>
internal sealed class EncabezadosOpenApi : IOpenApiOperationTransformer
{
    public Task TransformAsync(OpenApiOperation operacion, OpenApiOperationTransformerContext contexto, CancellationToken ct)
    {
        operacion.Parameters ??= [];
        operacion.Parameters.Add(Encabezado(RastroMiddleware.Encabezado,
            "Id de correlación (letras, dígitos, . _ -, hasta 64). Si no se manda, el organismo genera uno; siempre vuelve en la respuesta."));

        if (contexto.Description.ActionDescriptor.EndpointMetadata.OfType<Idempotente>().Any())
            operacion.Parameters.Add(Encabezado(IdempotenciaFilter.Encabezado,
                "Clave única por intención (hasta 100 caracteres). Un reintento con la misma clave devuelve la misma respuesta durante 24 h y no repite el efecto."));

        if (contexto.Description.ActionDescriptor.EndpointMetadata.OfType<ConApiKey>().Any())
            operacion.Parameters.Add(new OpenApiParameter { Name = RequiereApiKeyFilter.Encabezado, In = ParameterLocation.Header, Required = true,
                Description = "La API key de un sistema (Musa:ApiKeys). Operación de máquina: no es para el navegador.", Schema = Texto() });

        foreach (var respuesta in operacion.Responses?.Values.OfType<OpenApiResponse>() ?? [])
        {
            respuesta.Headers ??= new Dictionary<string, IOpenApiHeader>();
            respuesta.Headers[RastroMiddleware.Encabezado] = new OpenApiHeader { Description = "El id de correlación de esta petición.", Schema = Texto() };
        }
        return Task.CompletedTask;
    }

    private static OpenApiParameter Encabezado(string nombre, string descripcion) =>
        new() { Name = nombre, In = ParameterLocation.Header, Required = false, Description = descripcion, Schema = Texto() };

    private static OpenApiSchema Texto() => new() { Type = JsonSchemaType.String };
}
