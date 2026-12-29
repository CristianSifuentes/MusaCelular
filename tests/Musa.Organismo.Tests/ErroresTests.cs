using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Musa.Organismo.Tests;

/// <summary>ProblemDetails según RFC 9457 (lección 17) y un catálogo de errores que no puede quedarse atrás del código.</summary>
public sealed partial class ErroresTests(FabricaEnMemoria fabrica) : IClassFixture<FabricaEnMemoria>
{
    private static string Raiz()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
            if (File.Exists(Path.Combine(d.FullName, "MusaCelular.slnx"))) return d.FullName;
        throw new DirectoryNotFoundException("No se encontró MusaCelular.slnx.");
    }

    [GeneratedRegex(@"(?:Error\.(?:Validacion|Conflicto|NoEncontrado)\(|title: )""(?<c>[A-Z][A-Za-z]+\.[A-Za-z]+)""")]
    private static partial Regex CodigoEnElFuente();

    [Fact]
    public async Task Un_error_trae_type_instance_codigo_y_correlacion()
    {
        using var m = new HttpRequestMessage(HttpMethod.Get, "/api/obras/99999");
        m.Headers.Add("X-Correlation-Id", "prueba-rfc-9457");
        var r = await fabrica.CreateClient().SendAsync(m);

        Assert.Equal(HttpStatusCode.NotFound, r.StatusCode);
        Assert.Equal("application/problem+json", r.Content.Headers.ContentType?.MediaType);
        var p = await r.Content.ReadFromJsonAsync<JsonElement>();
        Assert.EndsWith("docs/errores.md#obra.noencontrada", p.GetProperty("type").GetString());
        Assert.Equal("/api/obras/99999", p.GetProperty("instance").GetString());
        Assert.Equal("Obra.NoEncontrada", p.GetProperty("codigo").GetString());
        Assert.Equal("prueba-rfc-9457", p.GetProperty("correlacionId").GetString());
        Assert.True(p.TryGetProperty("traceId", out _));
    }

    [Fact]
    public void Cada_codigo_del_fuente_esta_en_el_catalogo()
    {
        var raiz = Raiz();
        var catalogo = File.ReadAllText(Path.Combine(raiz, "docs", "errores.md"));
        var usados = Directory.EnumerateFiles(Path.Combine(raiz, "src"), "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}"))
            .SelectMany(f => CodigoEnElFuente().Matches(File.ReadAllText(f)).Select(m => m.Groups["c"].Value))
            .ToHashSet();

        Assert.True(usados.Count > 30, $"Solo se encontraron {usados.Count} códigos: ¿cambió la forma de declararlos?");
        Assert.Empty(usados.Where(c => !catalogo.Contains($"id=\"{c.ToLowerInvariant()}\"")).Order());
    }
}
