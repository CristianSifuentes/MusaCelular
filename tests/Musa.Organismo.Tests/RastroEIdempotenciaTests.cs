using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Musa.Organismo.Tests;

/// <summary>Corre solo con los adaptadores en memoria: crear pedidos de verdad en la base no es parte de esta prueba.</summary>
public sealed class FactSinMusaAttribute : FactAttribute
{
    public FactSinMusaAttribute() { if (Base.Cadena is not null) Skip = "Crea pedidos: corre solo en memoria (sin MUSA_CONN)."; }
}

/// <summary>Middleware contra filtro (lección 7): el rastro va en TODA respuesta; la idempotencia, solo en crear pedidos.</summary>
public sealed class RastroEIdempotenciaTests(WebApplicationFactory<Program> fabrica) : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly HttpClient _http = fabrica.CreateClient();

    [Fact]
    public async Task Toda_respuesta_lleva_su_id_de_correlacion_y_respeta_el_que_llega()
    {
        var propio = await _http.GetAsync("/api/obras/21");
        Assert.True(propio.Headers.TryGetValues("X-Correlation-Id", out var generado) && generado.Single().Length > 0);

        using var pedido = new HttpRequestMessage(HttpMethod.Get, "/api/obras/99999");          // también en los errores
        pedido.Headers.Add("X-Correlation-Id", "caja-7.turno-noche");
        var error = await _http.SendAsync(pedido);
        Assert.Equal(HttpStatusCode.NotFound, error.StatusCode);
        Assert.Equal("caja-7.turno-noche", error.Headers.GetValues("X-Correlation-Id").Single());

        using var sucio = new HttpRequestMessage(HttpMethod.Get, "/api/obras/21");
        sucio.Headers.TryAddWithoutValidation("X-Correlation-Id", "x\nFalso: log inyectado");     // no se acepta: se genera otro
        Assert.DoesNotContain("Falso", (await _http.SendAsync(sucio)).Headers.GetValues("X-Correlation-Id").Single());
    }

    [FactSinMusa]
    public async Task La_misma_Idempotency_Key_no_crea_dos_pedidos()
    {
        var cuerpo = new { clienteId = 7, sucursalId = 8, empleadoId = 8, lineas = new[] { new { productoId = 21, cantidad = 1 } } };
        async Task<HttpResponseMessage> Crear(string clave)
        {
            var m = new HttpRequestMessage(HttpMethod.Post, "/api/pedidos") { Content = JsonContent.Create(cuerpo) };
            m.Headers.Add("Idempotency-Key", clave);
            return await _http.SendAsync(m);
        }
        var clave = Guid.NewGuid().ToString();
        var primera = await Crear(clave);
        var reintento = await Crear(clave);
        var otra = await Crear(Guid.NewGuid().ToString());

        Assert.Equal(HttpStatusCode.Created, primera.StatusCode);
        Assert.Equal(HttpStatusCode.Created, reintento.StatusCode);
        var id = (await primera.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("pedidoId").GetInt32();
        Assert.Equal(id, (await reintento.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("pedidoId").GetInt32());
        Assert.NotEqual(id, (await otra.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("pedidoId").GetInt32());
        Assert.Equal("false", primera.Headers.GetValues("Idempotency-Replayed").Single());
        Assert.Equal("true", reintento.Headers.GetValues("Idempotency-Replayed").Single());
        Assert.NotNull(primera.Headers.Location);
        Assert.Equal(primera.Headers.Location, reintento.Headers.Location);
    }
}
