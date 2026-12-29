using System.Globalization;
using Grpc.Core;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Musa.Catalogo.Application;
using Musa.Catalogo.Contracts;
using Musa.SharedKernel;
using ContratoObra = Musa.Catalogo.Contracts.ObraEnVenta;
using ContratoReservada = Musa.Catalogo.Contracts.ObraReservada;

namespace Musa.Catalogo.Grpc;

/// <summary>Traducción entre los records de la membrana y los mensajes de protobuf, en los dos sentidos.</summary>
internal static class Traduccion
{
    public static string Dinero(decimal valor) => valor.ToString(CultureInfo.InvariantCulture);
    public static decimal Dinero(string texto) => decimal.Parse(texto, NumberStyles.Number, CultureInfo.InvariantCulture);

    public static ErrorMembrana AGrpc(Error e) => new() { Codigo = e.Codigo, Descripcion = e.Descripcion, Tipo = e.Tipo.ToString() };
    public static Error DesdeGrpc(ErrorMembrana e) => new(e.Codigo, e.Descripcion, Enum.Parse<TipoError>(e.Tipo));

    public static IEnumerable<Linea> AGrpc(IEnumerable<LineaAReservar> lineas) => lineas.Select(l => new Linea { ProductoId = l.ProductoId, Cantidad = l.Cantidad });
    public static IReadOnlyList<LineaAReservar> DesdeGrpc(IEnumerable<Linea> lineas) => [.. lineas.Select(l => new LineaAReservar(l.ProductoId, l.Cantidad))];
}

/// <summary>
/// El SERVIDOR: la membrana de Catálogo expuesta por gRPC. Usa la implementación LOCAL (clave «local»): si este mismo proceso
/// tuviera configurado el cliente remoto, el servidor no se llamaría a sí mismo en un bucle.
/// </summary>
public sealed class CatalogoGrpcServicio([FromKeyedServices(CatalogoLocal.Clave)] ICatalogoApi catalogo) : Catalogo.CatalogoBase
{
    public override async Task<ResultadoObra> ObtenerObra(ObtenerObraPeticion peticion, ServerCallContext ctx)
    {
        var r = await catalogo.ObtenerObraAsync(peticion.ProductoId, ctx.CancellationToken);
        return r.EsExito
            ? new ResultadoObra { Obra = new ObraEnVenta { ProductoId = r.Valor.ProductoId, Nombre = r.Valor.Nombre, Precio = Traduccion.Dinero(r.Valor.Precio) } }
            : new ResultadoObra { Error = Traduccion.AGrpc(r.Error!) };
    }

    public override async Task<ResultadoReserva> Reservar(ReservarPeticion peticion, ServerCallContext ctx)
    {
        var r = await catalogo.ReservarAsync(Traduccion.DesdeGrpc(peticion.Lineas), ctx.CancellationToken);
        if (!r.EsExito) return new ResultadoReserva { Error = Traduccion.AGrpc(r.Error!) };
        var reservadas = new Reservadas();
        reservadas.Obras.AddRange(r.Valor.Select(o => new ObraReservada
        {
            ProductoId = o.ProductoId, Nombre = o.Nombre, PrecioUnitario = Traduccion.Dinero(o.PrecioUnitario), Cantidad = o.Cantidad, StockRestante = o.StockRestante,
        }));
        return new ResultadoReserva { Reservadas = reservadas };
    }

    public override async Task<LiberarRespuesta> Liberar(LiberarPeticion peticion, ServerCallContext ctx)
    {
        await catalogo.LiberarAsync(Traduccion.DesdeGrpc(peticion.Lineas), ctx.CancellationToken);
        return new LiberarRespuesta();
    }
}

/// <summary>
/// El CLIENTE: ICatalogoApi implementada sobre gRPC. Para Ventas es la misma membrana; no sabe que Catálogo está en otro
/// proceso. Así se muda una célula: se cambia el adaptador, no a quien la llama.
/// </summary>
internal sealed class CatalogoApiPorGrpc(Catalogo.CatalogoClient cliente) : ICatalogoApi
{
    public async Task<Result<ContratoObra>> ObtenerObraAsync(int productoId, CancellationToken ct)
    {
        var r = await cliente.ObtenerObraAsync(new ObtenerObraPeticion { ProductoId = productoId }, cancellationToken: ct);
        return r.ResultadoCase == ResultadoObra.ResultadoOneofCase.Obra
            ? new ContratoObra(r.Obra.ProductoId, r.Obra.Nombre, Traduccion.Dinero(r.Obra.Precio))
            : Traduccion.DesdeGrpc(r.Error);
    }

    public async Task<Result<IReadOnlyList<ContratoReservada>>> ReservarAsync(IReadOnlyList<LineaAReservar> lineas, CancellationToken ct)
    {
        var peticion = new ReservarPeticion();
        peticion.Lineas.AddRange(Traduccion.AGrpc(lineas));
        var r = await cliente.ReservarAsync(peticion, cancellationToken: ct);
        if (r.ResultadoCase != ResultadoReserva.ResultadoOneofCase.Reservadas) return Traduccion.DesdeGrpc(r.Error);
        return Result<IReadOnlyList<ContratoReservada>>.De([.. r.Reservadas.Obras.Select(o =>
            new ContratoReservada(o.ProductoId, o.Nombre, Traduccion.Dinero(o.PrecioUnitario), o.Cantidad, o.StockRestante))]);
    }

    public async Task LiberarAsync(IReadOnlyList<LineaAReservar> lineas, CancellationToken ct)
    {
        var peticion = new LiberarPeticion();
        peticion.Lineas.AddRange(Traduccion.AGrpc(lineas));
        await cliente.LiberarAsync(peticion, cancellationToken: ct);
    }
}

public static class CatalogoGrpcModule
{
    public const string ClaveDireccion = "Musa:Celulas:Catalogo:DireccionGrpc";

    /// <summary>
    /// Siempre se registra el servidor. Si la configuración trae la dirección de un Catálogo REMOTO, la membrana que ven las
    /// demás células pasa a ser el cliente gRPC; sin ella, la local, como siempre.
    /// </summary>
    public static IServiceCollection AddCatalogoGrpc(this IServiceCollection services, IConfiguration configuracion)
    {
        services.AddGrpc(o => o.IgnoreUnknownServices = true);
        if (configuracion[ClaveDireccion] is { Length: > 0 } direccion)
        {
            services.AddGrpcClient<Catalogo.CatalogoClient>(o => o.Address = new Uri(direccion));
            services.AddScoped<ICatalogoApi, CatalogoApiPorGrpc>();
        }
        return services;
    }

    public static IEndpointRouteBuilder MapCatalogoGrpc(this IEndpointRouteBuilder app)
    {
        app.MapGrpcService<CatalogoGrpcServicio>();
        return app;
    }
}
