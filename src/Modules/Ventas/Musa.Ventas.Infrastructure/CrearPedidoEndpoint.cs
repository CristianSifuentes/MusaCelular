using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Musa.Membrana.Http;
using Musa.Ventas.Application;

namespace Musa.Ventas.Infrastructure;

/// <summary>
/// REPR (Request · Endpoint · Response), el último paso de la lección 23 del curso de Web API: el endpoint, su caso de uso y su
/// respuesta en UN archivo. Es la plantilla para un endpoint nuevo: se lee de arriba abajo sin saltar entre carpetas.
///
/// No rompe la separación de responsabilidades: aquí solo vive el TRANSPORTE (ruta, metadatos, Result → HTTP). Las reglas siguen
/// en CrearPedidoHandler (Application) y en el agregado Pedido (Domain). La firma tipada dice todo lo que puede salir: 201 con
/// el pedido o un ProblemDetails; OpenAPI lo deduce de ella.
/// </summary>
public static class CrearPedidoEndpoint
{
    public const string Nombre = "Ventas.CrearPedido";

    // ═══ FLUJO "CREAR PEDIDO" · PASO 1 · [Organismo] la célula Ventas recibe el POST
    // .NET convierte el JSON en CrearPedidoCommand e inyecta CrearPedidoHandler. Siguiente: PASO 2 en Musa.Ventas.Application/CrearPedido.cs
    public static RouteHandlerBuilder MapCrearPedido(this RouteGroupBuilder pedidos) =>
        pedidos.MapPost("/", ManejarAsync)
               .WithName(Nombre)
               .ConIdempotencia()   // Idempotency-Key: un reintento no crea un segundo pedido (lecciones 7 y 13)
               .WithSummary("Ejercicios 70 y 72: crea un pedido. Catálogo reserva el stock (atómico) y Ventas guarda; si falla, compensa")
               .WithDescription("""{ "clienteId": 7, "sucursalId": 8, "empleadoId": 8, "lineas": [ { "productoId": 21, "cantidad": 2 }, { "productoId": 23, "cantidad": 3 } ] }""")
               .ProducesProblem(StatusCodes.Status400BadRequest)
               .ProducesProblem(StatusCodes.Status409Conflict);

    // ═══ PASO 12 · éxito → 201 Created con Location; error → 400/404/409 según el TipoError.
    // El recibo (PASOS 13–14) puede llegar DESPUÉS de esta respuesta: corre en otro hilo.
    private static async Task<Results<Created<PedidoCreadoDto>, ProblemHttpResult>> ManejarAsync(
        CrearPedidoCommand cmd, CrearPedidoHandler handler, CancellationToken ct) =>
        ResultadosHttp.Creado(await handler.ManejarAsync(cmd, ct), p => $"/api/pedidos/{p.PedidoId}");
}
