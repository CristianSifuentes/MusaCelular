using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace Musa.Organismo.Tests;

/// <summary>Diseño REST (lección 21): el borrado lógico es DELETE, y la ruta vieja sigue viva avisando su reemplazo.</summary>
public sealed class DisenoRestTests(FabricaEnMemoria fabrica) : IClassFixture<FabricaEnMemoria>
{
    private readonly HttpClient _http = fabrica.CreateClient();

    [Fact]
    public async Task Retirar_es_DELETE_y_la_ruta_vieja_sigue_funcionando_con_aviso()
    {
        try
        {
            var borrada = await _http.DeleteAsync("/api/catalogo/obras/1");
            Assert.Equal(HttpStatusCode.OK, borrada.StatusCode);
            Assert.False((await borrada.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("activa").GetBoolean());
            Assert.False(borrada.Headers.Contains("Deprecation"));

            var vieja = await _http.PostAsync("/api/catalogo/obras/1/retirar", null);     // un cliente que no migró
            Assert.Equal(HttpStatusCode.OK, vieja.StatusCode);
            Assert.StartsWith("@", vieja.Headers.GetValues("Deprecation").Single());
            Assert.Contains("rel=\"successor-version\"", vieja.Headers.GetValues("Link").Single());
        }
        finally
        {
            await _http.PostAsync("/api/catalogo/obras/1/reactivar", null);
        }
    }

    [Fact]
    public async Task OpenAPI_marca_la_ruta_vieja_como_deprecated()
    {
        var doc = await _http.GetFromJsonAsync<JsonElement>("/openapi/v1.json");
        var vieja = doc.GetProperty("paths").GetProperty("/api/catalogo/obras/{id}/retirar").GetProperty("post");
        Assert.True(vieja.TryGetProperty("deprecated", out var d) && d.GetBoolean());
    }

    [Fact]
    public async Task Cada_transicion_del_pedido_es_su_propio_endpoint_y_lo_desconocido_sigue_siendo_400()
    {
        var doc = await _http.GetFromJsonAsync<JsonElement>("/openapi/v1.json");
        foreach (var accion in new[] { "enviar", "completar", "cancelar" })
            Assert.True(doc.GetProperty("paths").TryGetProperty($"/api/pedidos/{{id}}/{accion}", out _), accion);
        var r = await _http.PostAsync("/api/pedidos/1/teletransportar", null);
        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
        Assert.Equal("Pedido.AccionDesconocida", (await r.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("title").GetString());
    }
}
