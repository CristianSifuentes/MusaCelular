using System.Net.Http.Json;
using System.Text.Json;

namespace Musa.Organismo.Tests;

/// <summary>Minimal APIs 2026 (lección 23): con TypedResults, OpenAPI deduce la respuesta de la FIRMA del endpoint.</summary>
public sealed class MinimalApis2026Tests(FabricaEnMemoria fabrica) : IClassFixture<FabricaEnMemoria>
{
    private static string? Esquema(JsonElement operacion, string estado) =>
        operacion.GetProperty("responses").GetProperty(estado).GetProperty("content").GetProperty("application/json")
                 .GetProperty("schema").GetProperty("$ref").GetString();

    [Fact]
    public async Task OpenAPI_deduce_el_201_y_el_200_de_los_resultados_tipados()
    {
        var doc = await fabrica.CreateClient().GetFromJsonAsync<JsonElement>("/openapi/v1.json");
        var pedidos = doc.GetProperty("paths");

        var crear = pedidos.GetProperty("/api/pedidos").GetProperty("post");
        Assert.EndsWith("PedidoCreadoDto", Esquema(crear, "201"));          // nadie escribió .Produces<PedidoCreadoDto>(201)
        Assert.Equal(CrearPedidoNombre, crear.GetProperty("operationId").GetString());
        Assert.EndsWith("PedidoDto", Esquema(pedidos.GetProperty("/api/pedidos/{id}").GetProperty("get"), "200"));
        Assert.EndsWith("PedidoDto", Esquema(pedidos.GetProperty("/api/pedidos/{id}/cancelar").GetProperty("post"), "200"));
    }

    private const string CrearPedidoNombre = Musa.Ventas.Infrastructure.CrearPedidoEndpoint.Nombre;
}
