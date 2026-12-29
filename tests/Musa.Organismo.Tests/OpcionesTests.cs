using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Musa.Ribosoma;

namespace Musa.Organismo.Tests;

/// <summary>Options pattern (lección 10): la configuración tipada se valida al ARRANCAR, no cuando alguien pide una página.</summary>
public sealed class OpcionesTests
{
    [Fact]
    public void Los_valores_de_appsettings_llegan_tipados()
    {
        using var fabrica = new FabricaEnMemoria();
        var o = fabrica.Services.GetRequiredService<IOptionsMonitor<RibosomaOpciones>>().CurrentValue;
        Assert.Equal((20, 100), (o.TamanoPorDefecto, o.TamanoMaximo));
    }

    [Theory]
    [InlineData("TamanoPorDefecto", "500")]   // mayor que el máximo: la regla entre campos
    [InlineData("TamanoMaximo", "0")]         // fuera de [Range(1, 1000)]
    public void Una_configuracion_invalida_rompe_el_arranque(string clave, string valor)
    {
        using var fabrica = new FabricaEnMemoria().WithWebHostBuilder(b => b.UseSetting($"Musa:Ribosoma:{clave}", valor));
        var ex = Assert.ThrowsAny<Exception>(() => fabrica.Services);
        // El host puede envolverla (AggregateException): se busca en la cadena de causas.
        var causas = new List<Exception>();
        for (var e = ex; e is not null; e = e.InnerException) causas.Add(e);
        Assert.Contains(causas, e => e is OptionsValidationException);
    }
}
