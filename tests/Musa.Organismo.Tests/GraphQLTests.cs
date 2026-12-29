using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Musa.Persistencia;

namespace Musa.Organismo.Tests;

/// <summary>Cuenta comandos SQL con el contador global del electrocardiograma: no puede correr en paralelo con otras pruebas.</summary>
[CollectionDefinition(Nombre, DisableParallelization = true)]
public sealed class SinParalelo { public const string Nombre = "Sin paralelo"; }

/// <summary>GraphQL de lectura (lección 18): el esquema se publica y una consulta anidada es UN solo SQL (sin N+1).</summary>
[Collection(SinParalelo.Nombre)]
public sealed class GraphQLTests
{
    private static async Task<JsonElement> ConsultarAsync(HttpClient http, string consulta) =>
        await (await http.PostAsJsonAsync("/api/graphql", new { query = consulta })).Content.ReadFromJsonAsync<JsonElement>();

    [Fact]
    public async Task El_esquema_publica_el_pedido_con_su_cliente_y_sus_lineas()
    {
        using var fabrica = new FabricaEnMemoria();
        var r = await ConsultarAsync(fabrica.CreateClient(), "{ __type(name: \"Pedido\") { fields { name } } }");
        var campos = r.GetProperty("data").GetProperty("__type").GetProperty("fields").EnumerateArray().Select(f => f.GetProperty("name").GetString()).ToList();
        Assert.Equal(["pedidoId", "fechaPedido", "estado", "total", "cliente", "lineas"], campos);
    }

    [FactConMusa]
    public async Task Diez_pedidos_con_cliente_y_lineas_son_un_solo_SQL()
    {
        using var fabrica = new WebApplicationFactory<Program>();
        var http = fabrica.CreateClient();
        await ConsultarAsync(http, "{ pedido(id: 1) { pedidoId } }");          // calienta el modelo de EF y la conexión

        var antes = Electrocardiograma.Total;
        var r = await ConsultarAsync(http, "{ pedidos(primeros: 10) { pedidoId cliente { nombre apellido } lineas { producto cantidad precioUnitario } } }");
        var comandos = Electrocardiograma.Total - antes;

        var pedidos = r.GetProperty("data").GetProperty("pedidos").EnumerateArray().ToList();
        Assert.Equal(10, pedidos.Count);
        Assert.All(pedidos, p => Assert.NotEmpty(p.GetProperty("lineas").EnumerateArray()));
        Assert.Equal(1, comandos);                                              // con resolvers por campo serían 1 + 10 + 10·líneas
    }
}
