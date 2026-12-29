using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;

namespace Musa.Organismo.Tests;

/// <summary>API key (lección 14): las operaciones de máquina exigen la clave de un sistema; las demás no cambian.</summary>
public sealed class ApiKeyTests
{
    private const string Recalcular = "/api/ventas/mantenimiento/recalcular-totales";

    private static async Task<HttpResponseMessage> PostAsync(HttpClient http, string? clave)
    {
        var m = new HttpRequestMessage(HttpMethod.Post, Recalcular);
        if (clave is not null) m.Headers.Add("X-Api-Key", clave);
        return await http.SendAsync(m);
    }

    [Fact]
    public async Task Sin_clave_o_con_una_falsa_responde_401_y_con_la_buena_pasa()
    {
        using var fabrica = new FabricaEnMemoria();
        var http = fabrica.CreateClient();

        var sin = await PostAsync(http, null);
        Assert.Equal(HttpStatusCode.Unauthorized, sin.StatusCode);
        Assert.Equal("ApiKey.Falta", (await sin.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("title").GetString());
        Assert.Equal(HttpStatusCode.Unauthorized, (await PostAsync(http, "una-clave-inventada-de-muchos-caracteres")).StatusCode);
        Assert.NotEqual(HttpStatusCode.Unauthorized, (await PostAsync(http, "solo-desarrollo-no-usar-en-produccion")).StatusCode);   // sin base: 503
        Assert.Equal(HttpStatusCode.OK, (await http.GetAsync("/api/obras/1")).StatusCode);                                       // lo demás, igual
    }

    [Fact]
    public async Task Dos_claves_a_la_vez_permiten_rotar_sin_cortar_el_servicio()
    {
        using var fabrica = new FabricaEnMemoria().WithWebHostBuilder(b => b
            .UseSetting("Musa:ApiKeys:Sistemas:1:Sistema", "job-mantenimiento-nuevo")
            .UseSetting("Musa:ApiKeys:Sistemas:1:Clave", "clave-nueva-ya-desplegada-en-el-job"));
        var http = fabrica.CreateClient();
        Assert.NotEqual(HttpStatusCode.Unauthorized, (await PostAsync(http, "solo-desarrollo-no-usar-en-produccion")).StatusCode);
        Assert.NotEqual(HttpStatusCode.Unauthorized, (await PostAsync(http, "clave-nueva-ya-desplegada-en-el-job")).StatusCode);
    }

    [Fact]
    public async Task En_produccion_sin_claves_configuradas_queda_cerrado()
    {
        using var fabrica = new FabricaEnMemoria().WithWebHostBuilder(b => b.UseEnvironment("Production"));
        Assert.Equal(HttpStatusCode.Unauthorized, (await PostAsync(fabrica.CreateClient(), "solo-desarrollo-no-usar-en-produccion")).StatusCode);
    }

    [Fact]
    public void Una_clave_corta_rompe_el_arranque()
    {
        using var fabrica = new FabricaEnMemoria().WithWebHostBuilder(b => b.UseSetting("Musa:ApiKeys:Sistemas:0:Clave", "corta"));
        Assert.ThrowsAny<Exception>(() => fabrica.Services);
    }
}
