using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Musa.Catalogo.Contracts;
using Musa.Catalogo.Grpc;
using Musa.SharedKernel;

namespace Musa.Organismo.Tests;

/// <summary>
/// gRPC (lección 19): con Musa:Celulas:Catalogo:DireccionGrpc, Ventas le habla a Catálogo por gRPC sin cambiar una línea. Aquí
/// el «otro proceso» es el mismo TestServer: el cliente gRPC usa su handler, así que la llamada SÍ viaja serializada en protobuf
/// por HTTP/2, ida y vuelta, aunque no salga de la memoria.
/// </summary>
public sealed class GrpcTests
{
    private static Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory<Program> Fabrica() => new FabricaEnMemoria().WithWebHostBuilder(b => b
        .UseSetting(CatalogoGrpcModule.ClaveDireccion, "http://localhost")
        .ConfigureTestServices(s => s.AddGrpcClient<Catalogo.Grpc.Catalogo.CatalogoClient>(o => o.Address = new Uri("http://localhost"))
            .ConfigurePrimaryHttpMessageHandler(sp => ((TestServer)sp.GetRequiredService<IServer>()).CreateHandler())));

    [Fact]
    public async Task Ventas_crea_el_pedido_hablando_con_Catalogo_por_gRPC()
    {
        using var fabrica = Fabrica();
        using (var scope = fabrica.Services.CreateScope())
            Assert.Equal("CatalogoApiPorGrpc", scope.ServiceProvider.GetRequiredService<ICatalogoApi>().GetType().Name);

        var r = await fabrica.CreateClient().PostAsJsonAsync("/api/pedidos",
            new { clienteId = 7, sucursalId = 8, empleadoId = 8, lineas = new[] { new { productoId = 21, cantidad = 1 } } });
        Assert.Equal(HttpStatusCode.Created, r.StatusCode);
    }

    [Fact]
    public async Task La_membrana_remota_responde_igual_que_la_local_incluso_los_errores()
    {
        using var fabrica = Fabrica();
        using var scope = fabrica.Services.CreateScope();
        var remota = scope.ServiceProvider.GetRequiredService<ICatalogoApi>();
        var local = scope.ServiceProvider.GetRequiredKeyedService<ICatalogoApi>(CatalogoLocal.Clave);

        Assert.Equal((await local.ObtenerObraAsync(21, default)).Valor, (await remota.ObtenerObraAsync(21, default)).Valor);   // el precio, al centavo
        var noExiste = await remota.ObtenerObraAsync(99_999, default);
        Assert.Equal(("Obra.NoEncontrada", TipoError.NoEncontrado), (noExiste.Error!.Codigo, noExiste.Error.Tipo));        // un Result, no una excepción
    }
}
