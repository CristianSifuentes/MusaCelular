using System.Net;
using Microsoft.AspNetCore.Hosting;

namespace Musa.Organismo.Tests;

/// <summary>CORS (lección 22): un origen configurado pasa el preflight con las cabeceras del contrato; los demás, no.</summary>
public sealed class CorsTests
{
    private const string Tienda = "https://tienda.musa.example";

    private static HttpRequestMessage Preflight(string origen, string cabeceras)
    {
        var m = new HttpRequestMessage(HttpMethod.Options, "/api/pedidos");
        m.Headers.Add("Origin", origen);
        m.Headers.Add("Access-Control-Request-Method", "POST");
        m.Headers.Add("Access-Control-Request-Headers", cabeceras);
        return m;
    }

    private static string? Permitido(HttpResponseMessage r) =>
        r.Headers.TryGetValues("Access-Control-Allow-Origin", out var v) ? v.Single() : null;

    [Fact]
    public async Task Un_origen_configurado_pasa_el_preflight_con_las_cabeceras_del_contrato()
    {
        using var fabrica = new FabricaEnMemoria().WithWebHostBuilder(b => b.UseSetting("Musa:Cors:Origenes:0", Tienda));
        var http = fabrica.CreateClient();

        var ok = await http.SendAsync(Preflight(Tienda, "content-type,idempotency-key"));
        Assert.Equal(HttpStatusCode.NoContent, ok.StatusCode);
        Assert.Equal(Tienda, Permitido(ok));
        Assert.Contains("idempotency-key", ok.Headers.GetValues("Access-Control-Allow-Headers").Single(), StringComparison.OrdinalIgnoreCase);

        Assert.Null(Permitido(await http.SendAsync(Preflight("https://otra.example", "content-type"))));   // origen no listado
        var conClave = await http.SendAsync(Preflight(Tienda, "content-type,x-api-key"));                 // operación de máquina
        Assert.False(conClave.Headers.TryGetValues("Access-Control-Allow-Headers", out var h) && h.Single().Contains("x-api-key", StringComparison.OrdinalIgnoreCase));

        using var simple = new HttpRequestMessage(HttpMethod.Get, "/api/obras/1");
        simple.Headers.Add("Origin", Tienda);
        var respuesta = await http.SendAsync(simple);
        Assert.Equal(Tienda, Permitido(respuesta));
        Assert.Contains("X-Correlation-Id", respuesta.Headers.GetValues("Access-Control-Expose-Headers").Single());
    }

    [Fact]
    public async Task Sin_origenes_configurados_solo_el_mismo_origen()
    {
        using var fabrica = new FabricaEnMemoria();
        Assert.Null(Permitido(await fabrica.CreateClient().SendAsync(Preflight(Tienda, "content-type"))));
    }

    [Theory]
    [InlineData("*")]
    [InlineData("https://tienda.musa.example/")]
    [InlineData("https://tienda.musa.example/api")]
    [InlineData("tienda.musa.example")]
    public void Un_origen_mal_escrito_rompe_el_arranque(string origen)
    {
        using var fabrica = new FabricaEnMemoria().WithWebHostBuilder(b => b.UseSetting("Musa:Cors:Origenes:0", origen));
        Assert.ThrowsAny<Exception>(() => fabrica.Services);
    }
}
