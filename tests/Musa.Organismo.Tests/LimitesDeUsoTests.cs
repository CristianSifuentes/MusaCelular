using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;

namespace Musa.Organismo.Tests;

/// <summary>
/// Rate limiting (lección 15): el Dynabook admite una ráfaga y después responde 429 con Retry-After. La prueba usa una ráfaga
/// de 5 y un periodo de una hora (Musa:Limites): así no depende de cuánto tarde cada petición.
/// </summary>
public sealed class LimitesDeUsoTests
{
    [Fact]
    public async Task El_Dynabook_corta_el_bombardeo_y_dice_cuando_volver()
    {
        using var fabrica = new FabricaEnMemoria().WithWebHostBuilder(b => b      // el 95 responde 409 al instante; el límite actúa ANTES
            .UseSetting("Musa:Limites:DynabookRafaga", "5")
            .UseSetting("Musa:Limites:DynabookPeriodoSegundos", "3600"));
        var http = fabrica.CreateClient();

        var estados = new List<HttpStatusCode>();
        HttpResponseMessage? rechazada = null;
        for (var i = 0; i < 8; i++)
        {
            var r = await http.GetAsync("/api/consultas/ejercicios/95");
            estados.Add(r.StatusCode);
            if (r.StatusCode == HttpStatusCode.TooManyRequests) rechazada ??= r;
        }

        Assert.DoesNotContain(HttpStatusCode.TooManyRequests, estados.Take(5));   // la ráfaga entra entera
        Assert.All(estados.Skip(5), e => Assert.Equal(HttpStatusCode.TooManyRequests, e));
        Assert.NotNull(rechazada!.Headers.RetryAfter);
        Assert.Equal("Uso.Limite", (await rechazada.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("title").GetString());
        Assert.Equal(HttpStatusCode.OK, (await http.GetAsync("/api/obras/1")).StatusCode);    // lo demás no tiene límite
    }
}
