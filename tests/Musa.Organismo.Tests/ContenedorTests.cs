using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Musa.Catalogo.Contracts;
using Musa.Messaging;

namespace Musa.Organismo.Tests;

/// <summary>
/// Las VIDAS de la inyección de dependencias (lección 4): Transient, Scoped y Singleton. El organismo arranca en Production
/// con ValidateOnBuild y ValidateScopes; si alguien registra un Singleton que necesita un Scoped, esta prueba no arranca.
/// </summary>
public sealed class ContenedorTests
{
    [Fact]
    public void El_organismo_arranca_en_produccion_con_el_contenedor_validado()
    {
        using var fabrica = new WebApplicationFactory<Program>().WithWebHostBuilder(b => b.UseEnvironment("Production"));
        Assert.NotNull(fabrica.Services.GetRequiredService<IBusEventos>());
    }

    [Fact]
    public async Task Sin_base_el_organismo_usa_sus_adaptadores_en_memoria()
    {
        // MUSA_CONN puede estar definida en la máquina: la configuración de la prueba la apaga igual (lección 9).
        using var fabrica = new FabricaEnMemoria();
        var obra = await fabrica.CreateClient().GetAsync("/api/obras/1");      // la obra 1 existe en el adaptador en memoria
        Assert.Equal(System.Net.HttpStatusCode.OK, obra.StatusCode);
        using var scope = fabrica.Services.CreateScope();
        Assert.Equal("ObraRepositoryEnMemoria", scope.ServiceProvider.GetRequiredService<Musa.Catalogo.Application.IObraRepository>().GetType().Name);
    }

    [Fact]
    public void Las_membranas_son_Scoped_y_el_torrente_es_Singleton()
    {
        using var fabrica = new WebApplicationFactory<Program>();
        IServiceProvider raiz = fabrica.Services;

        // Singleton: una sola instancia en todo el organismo (el bus no guarda estado de una petición).
        Assert.Same(raiz.GetRequiredService<IBusEventos>(), raiz.GetRequiredService<IBusEventos>());

        // Scoped: una por petición. Dentro del mismo scope es la misma; en otro scope, otra (su DbContext no se comparte).
        using var a = raiz.CreateScope();
        using var b = raiz.CreateScope();
        Assert.Same(a.ServiceProvider.GetRequiredService<ICatalogoApi>(), a.ServiceProvider.GetRequiredService<ICatalogoApi>());
        Assert.NotSame(a.ServiceProvider.GetRequiredService<ICatalogoApi>(), b.ServiceProvider.GetRequiredService<ICatalogoApi>());

        // Y fuera de un scope, un Scoped no se puede pedir: ValidateScopes lo impide.
        Assert.Throws<InvalidOperationException>(() => raiz.GetRequiredService<ICatalogoApi>());
    }
}
