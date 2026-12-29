using System.Net.Http.Json;
using System.Text.Json;

namespace Musa.Organismo.Tests;

/// <summary>Las cabeceras del contrato aparecen en el documento OpenAPI (lección 13); quien lo lea sabe que existen.</summary>
public sealed class OpenApiTests(FabricaEnMemoria fabrica) : IClassFixture<FabricaEnMemoria>
{
    private static IEnumerable<string> Encabezados(JsonElement operacion) =>
        operacion.TryGetProperty("parameters", out var ps)
            ? ps.EnumerateArray().Where(p => p.GetProperty("in").GetString() == "header").Select(p => p.GetProperty("name").GetString()!)
            : [];

    [Fact]
    public async Task El_documento_anuncia_el_rastro_en_todo_y_la_idempotencia_donde_existe()
    {
        var doc = await fabrica.CreateClient().GetFromJsonAsync<JsonElement>("/openapi/v1.json");
        var rutas = doc.GetProperty("paths");

        var crearPedido = rutas.GetProperty("/api/pedidos").GetProperty("post");
        Assert.Contains("Idempotency-Key", Encabezados(crearPedido));
        Assert.Contains("X-Correlation-Id", Encabezados(crearPedido));

        var leerObra = rutas.GetProperty("/api/obras/{id}").GetProperty("get");
        Assert.Contains("X-Correlation-Id", Encabezados(leerObra));
        Assert.DoesNotContain("Idempotency-Key", Encabezados(leerObra));   // un GET ya es idempotente: no se anuncia
        Assert.True(leerObra.GetProperty("responses").GetProperty("200").GetProperty("headers").TryGetProperty("X-Correlation-Id", out _));
    }
}
