using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Musa.Organismo.Tests;

/// <summary>
/// La caché de la membrana de Catálogo (lección 6) nunca debe servir un dato viejo después de un cambio que pasó por el
/// organismo. Corre en memoria (sin MUSA_CONN) o contra la base; en la base, deja el precio como estaba.
/// </summary>
public sealed class CacheTests(WebApplicationFactory<Program> fabrica) : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly HttpClient _http = fabrica.CreateClient();

    private async Task<decimal> PrecioAsync(int id) =>
        (await _http.GetFromJsonAsync<JsonElement>($"/api/obras/{id}")).GetProperty("precio").GetDecimal();

    [Fact]
    public async Task Cambiar_el_precio_invalida_la_obra_en_cache()
    {
        var original = await PrecioAsync(21);                 // primera lectura: queda en caché
        Assert.Equal(original, await PrecioAsync(21));        // segunda: sale de la caché
        try
        {
            (await _http.PutAsJsonAsync("/api/catalogo/obras/21/precio", new { precio = original + 1 })).EnsureSuccessStatusCode();
            Assert.Equal(original + 1, await PrecioAsync(21)); // sin invalidar, seguiría el precio viejo hasta 30 s
        }
        finally
        {
            (await _http.PutAsJsonAsync("/api/catalogo/obras/21/precio", new { precio = original })).EnsureSuccessStatusCode();
        }
        Assert.Equal(original, await PrecioAsync(21));
    }
}
