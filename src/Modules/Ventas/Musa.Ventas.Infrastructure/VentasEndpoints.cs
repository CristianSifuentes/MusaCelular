using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Musa.Membrana.Http;
using Musa.Ribosoma;
using Musa.Ventas.Application;
using Musa.Ventas.Domain;

namespace Musa.Ventas.Infrastructure;

/// <summary>La membrana HTTP de Ventas: la célula registra SUS endpoints (lección 8). El organismo solo llama a app.MapVentas().</summary>
public static class VentasEndpoints
{
    public static IEndpointRouteBuilder MapVentas(this IEndpointRouteBuilder app)
    {
        app.MapRibosoma<VentasDbContext, Pedido>("Ventas", "pedidos", Capacidades.Lectura);

        var g = app.MapGroup("/api/pedidos").WithTags("Célula Ventas");

        // ═══ FLUJO "CREAR PEDIDO" · PASO 1 · [Organismo] Musa.Api
        // Entra el POST. .NET convierte el JSON en CrearPedidoCommand e inyecta CrearPedidoHandler.
        // Siguiente: PASO 2 en Musa.Ventas.Application/CrearPedido.cs
        g.MapPost("/", async (CrearPedidoCommand cmd, CrearPedidoHandler handler, CancellationToken ct) =>
            {
                var r = await handler.ManejarAsync(cmd, ct);
                // ═══ PASO 12 · [Organismo] éxito → 201 Created; error → ResultadosHttp traduce TipoError a 400/404/409.
                // El recibo (PASOS 13–14) puede llegar DESPUÉS de esta respuesta: corre en otro hilo.
                return r.EsExito ? Results.Created($"/api/pedidos/{r.Valor.PedidoId}", r.Valor) : ResultadosHttp.Problema(r.Error!);
            })
         .ConIdempotencia()   // Idempotency-Key: un reintento no crea un segundo pedido
         .WithSummary("Ejercicios 70 y 72: crea un pedido. Catálogo reserva el stock (atómico) y Ventas guarda; si falla, compensa")
         .WithDescription("""{ "clienteId": 7, "sucursalId": 8, "empleadoId": 8, "lineas": [ { "productoId": 21, "cantidad": 2 }, { "productoId": 23, "cantidad": 3 } ] }""")
         .Produces<PedidoCreadoDto>(StatusCodes.Status201Created)
         .ProducesProblem(StatusCodes.Status400BadRequest)
         .ProducesProblem(StatusCodes.Status409Conflict);

        g.MapGet("/{id:int}", async (int id, ObtenerPedidoHandler h, CancellationToken ct) => ResultadosHttp.Ok(await h.ManejarAsync(id, ct)))
         .WithSummary("Un pedido con sus líneas (el agregado completo)");

        // Una acción por endpoint (lección 21): las tres transiciones son rutas propias, cada una documentada por separado.
        // Las URLs no cambian; la ruta genérica de abajo solo queda para responder 400 a una acción que no existe.
        foreach (var (ruta, accion, resumen) in new[]
        {
            ("enviar", AccionPedido.Enviar, "En proceso → Enviado"),
            ("completar", AccionPedido.Completar, "Enviado → Completado"),
            ("cancelar", AccionPedido.Cancelar, "En proceso o Enviado → Cancelado; devuelve el stock"),
        })
            g.MapPost($"/{{id:int}}/{ruta}", async (int id, CambiarEstadoHandler h, CancellationToken ct) => ResultadosHttp.Ok(await h.ManejarAsync(id, accion, ct)))
             .WithSummary($"Máquina de estados: {resumen}");

        g.MapPost("/{id:int}/{accion}", async (int id, string accion, CambiarEstadoHandler h, CancellationToken ct) =>
                Enum.TryParse<AccionPedido>(accion, ignoreCase: true, out var a) && Enum.IsDefined(a)
                    ? ResultadosHttp.Ok(await h.ManejarAsync(id, a, ct))
                    : Results.Problem(statusCode: 400, title: "Pedido.AccionDesconocida", detail: "La acción debe ser enviar, completar o cancelar."))
         .WithSummary("Cualquier otra acción: 400 Pedido.AccionDesconocida (las válidas tienen su propia ruta)");

        // Operaciones de MÁQUINA (un job, no una persona): exigen la API key de un sistema (lección 14). Purgar borra pedidos.
        var m = app.MapGroup("/api/ventas/mantenimiento").WithTags("Célula Ventas").RequiereApiKey();
        m.MapPost("/recalcular-totales", async ([FromQuery] bool? simular, IMantenimientoVentas mant, CancellationToken ct) =>
                Results.Ok(await mant.RecalcularTotalesAsync(simular ?? true, ct)))
         .WithSummary("Ejercicio 77: detecta totales descuadrados y los corrige con UN UPDATE (?simular=false)");
        m.MapPost("/purgar-cancelados", async ([FromQuery] bool? simular, IMantenimientoVentas mant, CancellationToken ct) =>
                Results.Ok(await mant.PurgarCanceladosAsync(simular ?? true, ct)))
         .WithSummary("Ejercicio 78: borra los cancelados (hijos primero) en una transacción; simular = ROLLBACK");
        return app;
    }
}
