using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Musa.Catalogo.Contracts;
using Musa.Messaging;
using Musa.SharedKernel;
using Musa.Ventas.Contracts;

namespace Musa.Organismo.Tests;

/// <summary>
/// Pruebas de API en memoria reemplazando dependencias (lección 11 del curso de Web API). ConfigureTestServices corre
/// DESPUÉS de Program.cs: el último registro gana, así que cada doble sustituye al real sin tocar el código del organismo.
///
/// Es la idea de Kay aplicada a las pruebas: una célula se prueba con su vecina sustituida. Ventas solo conoce la MEMBRANA
/// de Catálogo (ICatalogoApi), así que se le puede poner delante un doble y Ventas no nota la diferencia.
///   · STUB: respuesta fija, sin lógica (Catálogo «sin stock»).
///   · FAKE: una implementación simple que funciona de verdad (un reloj detenido).
///   · ESPÍA: registra lo que recibe para preguntarle después (el bus).
/// </summary>
public sealed class CelulaAisladaTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 12, 24, 18, 30, 15, TimeSpan.Zero);

    private sealed class RelojDetenido : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => Ahora;
        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
    }

    private sealed class EspiaDelBus : IBusEventos
    {
        public ConcurrentQueue<IEventoIntegracion> Publicados { get; } = new();
        public ValueTask PublicarAsync(IEventoIntegracion evento, CancellationToken ct = default) { Publicados.Enqueue(evento); return ValueTask.CompletedTask; }
    }

    private sealed class CatalogoSinStock : ICatalogoApi
    {
        public Task<Result<ObraEnVenta>> ObtenerObraAsync(int productoId, CancellationToken ct) => Task.FromResult<Result<ObraEnVenta>>(new ObraEnVenta(productoId, "Stub", 1m));
        public Task<Result<IReadOnlyList<ObraReservada>>> ReservarAsync(IReadOnlyList<LineaAReservar> lineas, CancellationToken ct) =>
            Task.FromResult<Result<IReadOnlyList<ObraReservada>>>(Error.Conflicto("Obra.StockInsuficiente", "Stub: no queda nada."));
        public Task LiberarAsync(IReadOnlyList<LineaAReservar> lineas, CancellationToken ct) => Task.CompletedTask;
    }

    private static readonly object Pedido = new { clienteId = 7, sucursalId = 8, empleadoId = 8, lineas = new[] { new { productoId = 21, cantidad = 2 } } };

    [Fact]
    public async Task Ventas_crea_el_pedido_con_el_reloj_del_fake_y_libera_la_hormona()
    {
        var espia = new EspiaDelBus();
        using var fabrica = new FabricaEnMemoria().WithWebHostBuilder(b => b.ConfigureTestServices(s =>
        {
            s.AddSingleton<TimeProvider>(new RelojDetenido());
            s.AddSingleton<IBusEventos>(espia);
        }));
        var http = fabrica.CreateClient();

        var creado = await http.PostAsJsonAsync("/api/pedidos", Pedido);
        Assert.Equal(HttpStatusCode.Created, creado.StatusCode);
        var id = (await creado.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("pedidoId").GetInt32();

        var pedido = await http.GetFromJsonAsync<JsonElement>($"/api/pedidos/{id}");
        Assert.Equal(Ahora.UtcDateTime, pedido.GetProperty("fechaPedido").GetDateTime());   // el «ahora» lo puso el fake

        var hormona = Assert.IsType<PedidoCreado>(Assert.Single(espia.Publicados, e => e is PedidoCreado));
        Assert.Equal((id, 7, 2), (hormona.PedidoId, hormona.ClienteId, hormona.Lineas.Single().Cantidad));
    }

    [Fact]
    public async Task Ventas_respeta_el_no_de_Catalogo_sin_conocer_a_Catalogo()
    {
        var espia = new EspiaDelBus();
        using var fabrica = new FabricaEnMemoria().WithWebHostBuilder(b => b.ConfigureTestServices(s =>
        {
            s.AddScoped<ICatalogoApi, CatalogoSinStock>();
            s.AddSingleton<IBusEventos>(espia);
        }));

        var r = await fabrica.CreateClient().PostAsJsonAsync("/api/pedidos", Pedido);

        Assert.Equal(HttpStatusCode.Conflict, r.StatusCode);
        Assert.Equal("Obra.StockInsuficiente", (await r.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("title").GetString());
        Assert.DoesNotContain(espia.Publicados, e => e is PedidoCreado);                    // sin reserva, no hay pedido ni hormona
    }
}
