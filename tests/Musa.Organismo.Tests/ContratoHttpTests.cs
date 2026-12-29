using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Routing.Patterns;
using Microsoft.Extensions.DependencyInjection;

namespace Musa.Organismo.Tests;

/// <summary>
/// FUNCIONES DE APTITUD del contrato HTTP (lección 1 del curso de Web API): no necesitan la base. Levantan el organismo y
/// leen la tabla de rutas que ASP.NET armó. Si alguien agrega un endpoint que rompe la convención, la prueba lo dice antes
/// de que lo note un cliente: así el organismo puede crecer sin perder la forma.
/// </summary>
public sealed class ContratoHttpTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly IReadOnlyList<(string Ruta, string Verbo)> _endpoints;

    public ContratoHttpTests(WebApplicationFactory<Program> fabrica)
    {
        var fuente = fabrica.Services.GetRequiredService<EndpointDataSource>();
        _endpoints = [.. fuente.Endpoints.OfType<RouteEndpoint>()
            .Where(e => e.RoutePattern.RawText?.StartsWith("/openapi", StringComparison.Ordinal) != true)
            .SelectMany(e => (e.Metadata.GetMetadata<IHttpMethodMetadata>()?.HttpMethods ?? ["(sin verbo)"])
                .Select(v => (Ruta: Normalizar(e.RoutePattern), Verbo: v)))];
    }

    /// <summary>La ruta con sus parámetros sin restricciones ({id:int} → {id}) y sin la barra final.</summary>
    private static string Normalizar(RoutePattern patron) =>
        "/" + string.Join('/', patron.PathSegments.Select(s => string.Concat(s.Parts.Select(p => p switch
        {
            RoutePatternLiteralPart l => l.Content,
            RoutePatternParameterPart q => "{" + q.Name + "}",
            RoutePatternSeparatorPart sep => sep.Content,
            _ => "?",
        }))));

    [Fact]
    public void Todo_endpoint_vive_bajo_api() =>
        Assert.All(_endpoints, e => Assert.StartsWith("/api/", e.Ruta));

    [Fact]
    public void Las_rutas_van_en_minusculas()
    {
        // Solo los literales: los nombres de parámetro ({productoId}) son C#, no parte de la URL que ve el cliente.
        var conMayusculas = _endpoints.Where(e => e.Ruta.Split('/').Any(s => !s.StartsWith('{') && s != s.ToLowerInvariant())).ToList();
        Assert.Empty(conMayusculas);
    }

    [Fact]
    public void Todo_endpoint_declara_su_verbo() =>
        Assert.DoesNotContain(_endpoints, e => e.Verbo == "(sin verbo)");

    [Fact]
    public void Ningun_verbo_y_ruta_se_repite()
    {
        var repetidos = _endpoints.GroupBy(e => (e.Ruta, e.Verbo)).Where(g => g.Count() > 1).Select(g => $"{g.Key.Verbo} {g.Key.Ruta}").ToList();
        Assert.Empty(repetidos);
    }
}
