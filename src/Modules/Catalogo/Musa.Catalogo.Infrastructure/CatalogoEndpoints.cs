using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Musa.Membrana.Http;
using Musa.Ribosoma;
using Musa.Catalogo.Application;
using Musa.Catalogo.Contracts;
using Musa.Catalogo.Domain;

namespace Musa.Catalogo.Infrastructure;

public sealed record CuerpoPrecio(decimal Precio);
public sealed record CuerpoCantidad(int Cantidad);
public sealed record CuerpoSubirPrecios(decimal Porcentaje, bool Simular = true);

/// <summary>
/// La membrana HTTP de Catálogo: la célula registra SUS endpoints (lección 8 del curso de Web API). El organismo solo llama
/// a app.MapCatalogo(); no conoce handlers ni cuerpos. Lo que ESCRIBE pasa por los casos de uso, nunca por el ribosoma.
/// </summary>
public static class CatalogoEndpoints
{
    public static IEndpointRouteBuilder MapCatalogo(this IEndpointRouteBuilder app)
    {
        // Lecturas genéricas: las categorías no tienen reglas (CRUD completo); las obras SÍ, así que el ribosoma solo las lee.
        app.MapRibosoma<CatalogoDbContext, Categoria>("Catálogo", "categorias");
        app.MapRibosoma<CatalogoDbContext, Obra>("Catálogo", "obras", Capacidades.Lectura);

        app.MapGet("/api/obras/{id:int}", async (int id, ICatalogoApi catalogo, CancellationToken ct) =>
                ResultadosHttp.Ok(await catalogo.ObtenerObraAsync(id, ct)))
           .WithTags("Célula Catálogo")
           .WithSummary("Pide una obra a Catálogo por su MEMBRANA (ICatalogoApi), como lo haría otra célula")
           .WithDescription("Prueba 1 (existe), 21 (existe), 29 (sin base: retirada → 409) y 99999 (no existe → 404).");

        var g = app.MapGroup("/api/catalogo/obras").WithTags("Célula Catálogo");
        g.MapPost("/", async (CatalogarObraCommand cmd, CatalogarObraHandler h, CancellationToken ct) =>
            {
                var r = await h.ManejarAsync(cmd, ct);
                return r.EsExito ? Results.Created($"/api/catalogo/obras/{r.Valor.ProductoId}", r.Valor) : ResultadosHttp.Problema(r.Error!);
            })
         .WithSummary("Cataloga una obra nueva (el ADN valida; la base rechaza códigos duplicados o categorías inexistentes)");
        g.MapPut("/{id:int}/precio", async (int id, CuerpoPrecio b, CambiarPrecioHandler h, CancellationToken ct) => ResultadosHttp.Ok(await h.ManejarAsync(id, b.Precio, ct)))
         .WithSummary("Cambia el precio → hormona PrecioActualizado → la auditoría la anota (ejercicio 74 sin trigger)");
        g.MapPost("/{id:int}/reponer", async (int id, CuerpoCantidad b, ReponerStockHandler h, CancellationToken ct) => ResultadosHttp.Ok(await h.ManejarAsync(id, b.Cantidad, ct)))
         .WithSummary("Repone stock");
        // Retirar es un borrado LÓGICO (Activo = 0): en REST es DELETE (lección 21). La fila no se borra: la historia de
        // ventas la sigue referenciando, y se puede reactivar.
        g.MapDelete("/{id:int}", async (int id, RetirarObraHandler h, CancellationToken ct) => ResultadosHttp.Ok(await h.ManejarAsync(id, retirar: true, ct)))
         .WithSummary("Retira la obra de la venta: borrado lógico (Activo = 0); se reactiva con POST …/reactivar");
        g.MapPost("/{id:int}/retirar", async (int id, RetirarObraHandler h, CancellationToken ct) => ResultadosHttp.Ok(await h.ManejarAsync(id, retirar: true, ct)))
         .ObsoletaDesde(new DateOnly(2026, 12, 28), "DELETE /api/catalogo/obras/{id}")
         .WithSummary("OBSOLETA: usa DELETE /api/catalogo/obras/{id}. Sigue funcionando y avisa con Deprecation y Link");
        g.MapPost("/{id:int}/reactivar", async (int id, RetirarObraHandler h, CancellationToken ct) => ResultadosHttp.Ok(await h.ManejarAsync(id, retirar: false, ct)))
         .WithSummary("Vuelve a poner la obra a la venta");
        g.MapPost("/{id:int}/reservar", async (int id, CuerpoCantidad b, ReservarStockHandler h, CancellationToken ct) => ResultadosHttp.Ok(await h.ManejarAsync(id, b.Cantidad, ct)))
         .WithSummary("Ejercicio 95: reserva SIN sobreventa (UPDATE … WHERE Stock >= @n, atómico)")
         .WithDescription("Prueba con la obra 14 (poco stock): 5 unidades y luego 100. La segunda devuelve 409.");

        var c = app.MapGroup("/api/catalogo").WithTags("Célula Catálogo");
        c.MapPost("/categorias/{id:int}/subir-precios", async (int id, CuerpoSubirPrecios b, SubirPreciosHandler h, CancellationToken ct) =>
                ResultadosHttp.Ok(await h.ManejarAsync(id, b.Porcentaje, b.Simular, ct)))
         .WithSummary("Ejercicios 74 y 75: sube un % y devuelve el antes y el después (UPDATE … OUTPUT). simular = true no escribe");
        c.MapPost("/importar", async (HttpRequest req, [FromQuery] bool? simular, ImportarCatalogoHandler h, CancellationToken ct) =>
            {
                using var lector = new StreamReader(req.Body);
                return ResultadosHttp.Ok(await h.ManejarAsync(await lector.ReadToEndAsync(ct), simular ?? true, ct));
            })
         .Accepts<string>("text/csv")
         .WithSummary("Ejercicio 76: MERGE desde un CSV (staging). ?simular=false para aplicar")
         .WithDescription("Cuerpo text/csv:\nCodigoProducto,NombreProducto,CategoriaID,Precio,Stock\nPINT-002,Acuarela Puerto de Valparaíso,1,359.99,50\nLIB-005,Guayasamín - Obra Esencial,6,19.99,120");
        return app;
    }
}
