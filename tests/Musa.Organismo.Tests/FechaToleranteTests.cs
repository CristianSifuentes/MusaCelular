using System.Text.Json;
using Musa.Membrana.Http;

namespace Musa.Organismo.Tests;

/// <summary>JsonConverter propio (lección 12): generoso al leer, estricto al escribir.</summary>
public sealed class FechaToleranteTests
{
    private static readonly JsonSerializerOptions Opciones = new() { Converters = { new FechaTolerante() } };
    private sealed record Empleado(DateOnly FechaIngreso);

    [Theory]
    [InlineData("2024-03-01")]                     // lo de siempre
    [InlineData("2024-03-01T00:00:00")]            // un DateTime sin zona
    [InlineData("2024-03-01T23:30:00-05:00")]      // con zona: cuenta la fecha escrita, no la de UTC (que sería el 2)
    [InlineData("2024-03-01T10:00:00Z")]
    public void Acepta_la_fecha_y_tambien_una_fecha_con_hora(string entrada) =>
        Assert.Equal(new DateOnly(2024, 3, 1), JsonSerializer.Deserialize<Empleado>($$"""{"FechaIngreso":"{{entrada}}"}""", Opciones)!.FechaIngreso);

    [Fact]
    public void Escribe_siempre_igual_que_antes() =>
        Assert.Equal("""{"FechaIngreso":"2024-03-01"}""", JsonSerializer.Serialize(new Empleado(new DateOnly(2024, 3, 1)), Opciones));

    [Theory]
    [InlineData("\"01/03/2024\"")]                 // ambiguo (¿1 de marzo o 3 de enero?): se rechaza, no se adivina
    [InlineData("\"mañana\"")]
    [InlineData("20240301")]                       // un número no es una fecha
    public void Lo_que_no_es_una_fecha_se_rechaza(string entrada) =>
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<Empleado>($$"""{"FechaIngreso":{{entrada}}}""", Opciones));
}
