using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace Musa.Organismo.Tests;

/// <summary>
/// Los ficheros .http (lección 16) valen porque viven con el código… si se actualizan con él. Esta función de aptitud lo
/// garantiza: cada petición de Musa.Api.http debe caer en una ruta que el organismo atiende con ese verbo.
/// </summary>
public sealed partial class FicheroHttpTests(FabricaEnMemoria fabrica) : IClassFixture<FabricaEnMemoria>
{
    [GeneratedRegex(@"^(GET|POST|PUT|PATCH|DELETE) \{\{base\}\}(?<ruta>/[^?\s]*)")]
    private static partial Regex Peticion();

    private static string Fichero()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
            if (File.Exists(Path.Combine(d.FullName, "MusaCelular.slnx"))) return Path.Combine(d.FullName, "src", "Musa.Api", "Musa.Api.http");
        throw new FileNotFoundException("No se encontró la raíz del repositorio (MusaCelular.slnx).");
    }

    [Fact]
    public void Cada_peticion_del_fichero_http_existe_en_el_organismo()
    {
        var rutas = fabrica.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>()
            .SelectMany(e => (e.Metadata.GetMetadata<IHttpMethodMetadata>()?.HttpMethods ?? []).Select(v => (Verbo: v,
                Patron: new Regex("^" + Regex.Replace(e.RoutePattern.RawText!.TrimEnd('/'), @"\{[^}]+\}", "[^/]+") + "/?$"))))
            .ToList();

        var peticiones = File.ReadLines(Fichero()).Select(l => Peticion().Match(l)).Where(m => m.Success)
            .Select(m => (Verbo: m.Groups[1].Value, Ruta: Regex.Replace(m.Groups["ruta"].Value, @"\{\{[^}]+\}\}", "1"))).ToList();

        Assert.NotEmpty(peticiones);
        var huerfanas = peticiones.Where(p => !rutas.Any(r => r.Verbo == p.Verbo && r.Patron.IsMatch(p.Ruta))).Select(p => $"{p.Verbo} {p.Ruta}").ToList();
        Assert.Empty(huerfanas);
    }
}
