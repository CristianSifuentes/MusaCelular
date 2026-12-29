using System.ComponentModel.DataAnnotations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Musa.Ribosoma;

/// <summary>
/// La configuración del ribosoma como clase tipada (Options pattern, lección 10 del curso de Web API), 1:1 con la sección
/// Musa:Ribosoma de appsettings.json. Antes eran dos números escritos en el código (20 y 100).
/// </summary>
public sealed class RibosomaOpciones
{
    public const string Seccion = "Musa:Ribosoma";

    /// <summary>Filas por página si el cliente no manda ?tamano.</summary>
    [Range(1, 1000)]
    public int TamanoPorDefecto { get; set; } = 20;

    /// <summary>El tope: ?tamano=100000 no debe poder leer media tabla de una vez.</summary>
    [Range(1, 1000)]
    public int TamanoMaximo { get; set; } = 100;
}

public static class RibosomaModule
{
    /// <summary>
    /// ValidateOnStart: una configuración inválida rompe el ARRANQUE, no la primera petición que la usa. Además de los rangos
    /// ([Range]), una regla entre dos campos que los atributos no expresan: el valor por defecto no puede superar el máximo.
    /// Los handlers leen IOptionsMonitor (CurrentValue): si appsettings.json cambia, la próxima página ya usa el valor nuevo,
    /// sin reiniciar el organismo.
    /// </summary>
    public static IServiceCollection AddRibosoma(this IServiceCollection services, IConfiguration configuracion)
    {
        services.AddOptions<RibosomaOpciones>()
                .Bind(configuracion.GetSection(RibosomaOpciones.Seccion))
                .ValidateDataAnnotations()
                .Validate(o => o.TamanoPorDefecto <= o.TamanoMaximo, "Musa:Ribosoma:TamanoPorDefecto no puede ser mayor que TamanoMaximo.")
                .ValidateOnStart();
        return services;
    }
}
