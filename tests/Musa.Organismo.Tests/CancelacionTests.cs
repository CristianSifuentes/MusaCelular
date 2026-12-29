using Musa.Catalogo.Contracts;
using Musa.Messaging;
using Musa.SharedKernel;
using Musa.Ventas.Application;
using Musa.Ventas.Contracts;
using Musa.Ventas.Domain;

namespace Musa.Organismo.Tests;

/// <summary>
/// El token de cancelación (lección 20): se respeta ANTES de guardar; DESPUÉS de guardar, el flujo se completa. Si el cliente
/// cierra la conexión justo después del INSERT, el pedido existe: compensar (devolver el stock) dejaría un pedido sin
/// mercadería apartada, y no avisar dejaría un pedido sin recibo.
/// </summary>
public sealed class CancelacionTests
{
    /// <summary>Guarda en memoria y, apenas guarda, «el cliente cierra la pestaña».</summary>
    private sealed class RepositorioQueCancelaAlGuardar(CancellationTokenSource cliente) : IPedidoRepository
    {
        public List<Pedido> Guardados { get; } = [];
        public Task AgregarAsync(Pedido pedido, CancellationToken ct) { Guardados.Add(pedido); cliente.Cancel(); return Task.CompletedTask; }
        public Task<Pedido?> ObtenerAsync(int pedidoId, CancellationToken ct) => Task.FromResult(Guardados.FirstOrDefault());
        public Task GuardarAsync(CancellationToken ct) { cliente.Cancel(); return Task.CompletedTask; }
    }

    /// <summary>Como el Channel real: con el token cancelado, publicar lanza OperationCanceledException.</summary>
    private sealed class BusQueRespetaElToken : IBusEventos
    {
        public List<IEventoIntegracion> Publicados { get; } = [];
        public ValueTask PublicarAsync(IEventoIntegracion evento, CancellationToken ct = default)
        {
            ct.ThrowIfCancellationRequested();
            Publicados.Add(evento);
            return ValueTask.CompletedTask;
        }
    }

    private sealed class CatalogoQueAnotaLiberaciones : ICatalogoApi
    {
        public int Liberaciones { get; private set; }
        public Task<Result<ObraEnVenta>> ObtenerObraAsync(int productoId, CancellationToken ct) => throw new NotSupportedException();
        public Task<Result<IReadOnlyList<ObraReservada>>> ReservarAsync(IReadOnlyList<LineaAReservar> lineas, CancellationToken ct) =>
            Task.FromResult(Result<IReadOnlyList<ObraReservada>>.De([.. lineas.Select(l => new ObraReservada(l.ProductoId, "Obra", 10m, l.Cantidad, 5))]));
        public Task LiberarAsync(IReadOnlyList<LineaAReservar> lineas, CancellationToken ct) { Liberaciones++; return Task.CompletedTask; }
    }

    [Fact]
    public async Task Si_el_cliente_cancela_despues_de_guardar_el_pedido_no_se_compensa_y_se_avisa()
    {
        using var cliente = new CancellationTokenSource();
        var (catalogo, repo, bus) = (new CatalogoQueAnotaLiberaciones(), new RepositorioQueCancelaAlGuardar(cliente), new BusQueRespetaElToken());
        var handler = new CrearPedidoHandler(catalogo, repo, bus, TimeProvider.System);

        var r = await handler.ManejarAsync(new CrearPedidoCommand(7, 8, 8, [new LineaSolicitada(21, 2)]), cliente.Token);

        Assert.True(r.EsExito);                                        // el pedido quedó guardado: eso es lo que se responde
        Assert.Single(repo.Guardados);
        Assert.Equal(0, catalogo.Liberaciones);                        // NO se devolvió el stock de un pedido que existe
        Assert.Single(bus.Publicados.OfType<PedidoCreado>());          // y el recibo sale igual
    }
}
