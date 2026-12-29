using GraphQL;
using GraphQL.Types;
using Microsoft.EntityFrameworkCore;
using Musa.Consultas.Application;
using Musa.Consultas.Application.Modelo;

namespace Musa.Api;

/// <summary>
/// GraphQL como BFF de LECTURA sobre la célula Consultas (lección 18 del curso de Web API).
///
/// Lo que el autor advierte y aquí se respeta:
///   · No es la norma: el organismo sigue siendo REST. GraphQL solo agrega datos para una pantalla («el pedido con su cliente
///     y sus líneas») que en REST serían tres llamadas. No hay mutaciones: escribir pasa por los casos de uso de cada célula.
///   · N+1: si cada campo anidado (cliente, líneas, producto) tuviera su propio resolver contra la base, 10 pedidos con 3 líneas
///     serían 1 + 10 + 30 consultas. Aquí el resolver RAÍZ proyecta todo en UNA consulta de EF; los campos anidados solo leen
///     propiedades del objeto ya cargado. Se trae un poco de más (aunque el cliente no pida las líneas), a cambio de un SQL fijo.
///   · Los tipos de GraphQL son Singleton: IMusaLectura (Scoped) se pide en cada resolución a RequestServices, nunca al constructor.
/// </summary>
public sealed class MusaSchema : Schema
{
    public MusaSchema(IServiceProvider servicios) : base(servicios) => Query = servicios.GetRequiredService<ConsultaGql>();
}

public sealed record ClienteGql(int ClienteId, string Nombre, string Apellido);
public sealed record LineaGql(int ProductoId, string Producto, int Cantidad, decimal PrecioUnitario);
public sealed record PedidoGql(int PedidoId, DateTime FechaPedido, string Estado, decimal Total, ClienteGql Cliente, IReadOnlyList<LineaGql> Lineas);

public sealed class ClienteGqlTipo : ObjectGraphType<ClienteGql>
{
    public ClienteGqlTipo()
    {
        Name = "Cliente";
        Field(c => c.ClienteId);
        Field(c => c.Nombre);
        Field(c => c.Apellido);
    }
}

public sealed class LineaGqlTipo : ObjectGraphType<LineaGql>
{
    public LineaGqlTipo()
    {
        Name = "Linea";
        Field(l => l.ProductoId);
        Field(l => l.Producto).Description("El nombre de la obra.");
        Field(l => l.Cantidad);
        Field(l => l.PrecioUnitario).Description("La FOTO: el precio al momento de la venta, no el de hoy.");
    }
}

public sealed class PedidoGqlTipo : ObjectGraphType<PedidoGql>
{
    public PedidoGqlTipo()
    {
        Name = "Pedido";
        Field(p => p.PedidoId);
        Field(p => p.FechaPedido);
        Field(p => p.Estado);
        Field(p => p.Total);
        Field<NonNullGraphType<ClienteGqlTipo>>("cliente").Resolve(ctx => ctx.Source.Cliente);
        Field<NonNullGraphType<ListGraphType<NonNullGraphType<LineaGqlTipo>>>>("lineas").Resolve(ctx => ctx.Source.Lineas);
    }
}

public sealed class ConsultaGql : ObjectGraphType
{
    public ConsultaGql()
    {
        Name = "Consulta";
        Field<NonNullGraphType<ListGraphType<NonNullGraphType<PedidoGqlTipo>>>>("pedidos")
            .Description("Los pedidos más recientes, con su cliente y sus líneas, en UNA consulta SQL.")
            .Argument<IntGraphType>("primeros", "Cuántos (1 a 50; 10 si no se indica).")
            .ResolveAsync(async ctx =>
            {
                var n = Math.Clamp(ctx.GetArgument("primeros", 10), 1, 50);
                var db = ctx.RequestServices!.GetRequiredService<IMusaLectura>();
                return await Proyectar(db.Pedidos.OrderByDescending(p => p.FechaPedido).ThenBy(p => p.PedidoId).Take(n)).ToListAsync(ctx.CancellationToken);
            });
        Field<PedidoGqlTipo>("pedido")
            .Description("Un pedido por su id, o null si no existe.")
            .Argument<NonNullGraphType<IntGraphType>>("id")
            .ResolveAsync(async ctx =>
            {
                var id = ctx.GetArgument<int>("id");
                var db = ctx.RequestServices!.GetRequiredService<IMusaLectura>();
                return await Proyectar(db.Pedidos.Where(p => p.PedidoId == id)).FirstOrDefaultAsync(ctx.CancellationToken);
            });
    }

    /// <summary>La proyección que EF traduce a UN SELECT con JOIN: el antídoto del N+1.</summary>
    private static IQueryable<PedidoGql> Proyectar(IQueryable<Pedido> pedidos) =>
        pedidos.Select(p => new PedidoGql(p.PedidoId, p.FechaPedido, p.Estado, p.Total,
            new ClienteGql(p.Cliente.ClienteId, p.Cliente.Nombre, p.Cliente.Apellido),
            p.Detalles.OrderBy(d => d.DetalleId).Select(d => new LineaGql(d.ProductoId, d.Producto.NombreProducto, d.Cantidad, d.PrecioUnitario)).ToList()));
}
