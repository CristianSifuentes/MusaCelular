using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Musa.Membrana.Http;

/// <summary>
/// Un JsonConverter propio (lección 12 del curso de Web API) para DateOnly: ESTRICTO AL ESCRIBIR, GENEROSO AL LEER (ley de
/// Postel), que es lo que deja evolucionar un contrato sin romper a quien llama.
///
/// System.Text.Json solo acepta "2024-03-01" para un DateOnly: un cliente que manda "2024-03-01T00:00:00Z" (lo que escribe un
/// DateTime de JavaScript o de otro lenguaje) recibía 400. Aquí se acepta también una fecha con hora, con o sin zona, y se toma
/// la FECHA tal como vino escrita (sin convertir de zona: «1 de marzo» es 1 de marzo en cualquier país de Musa). Lo que sale
/// no cambia: siempre "yyyy-MM-dd".
///
/// La trampa que advierte la lección: Read no puede quedar vacío ni a medias. Si el texto no es una fecha, se lanza JsonException
/// y ASP.NET responde 400 con el campo exacto.
/// </summary>
public sealed class FechaTolerante : JsonConverter<DateOnly>
{
    private const string Formato = "yyyy-MM-dd";

    public override DateOnly Read(ref Utf8JsonReader lector, Type tipo, JsonSerializerOptions opciones)
    {
        if (lector.TokenType != JsonTokenType.String) throw new JsonException("Se esperaba una fecha como texto (\"yyyy-MM-dd\").");
        var texto = lector.GetString()!;
        if (DateOnly.TryParseExact(texto, Formato, CultureInfo.InvariantCulture, DateTimeStyles.None, out var fecha)) return fecha;
        // Solo ISO 8601 con hora ("yyyy-MM-ddT…"): "01/03/2024" es ambiguo (¿1 de marzo o 3 de enero?) y no se adivina.
        // La fecha se toma de los 10 primeros caracteres, tal como vino escrita, sin pasarla a otra zona.
        if (texto.Length > 10 && texto[10] == 'T'
            && DateTimeOffset.TryParse(texto, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out _)
            && DateOnly.TryParseExact(texto.AsSpan(0, 10), Formato, CultureInfo.InvariantCulture, DateTimeStyles.None, out fecha))
            return fecha;
        throw new JsonException($"«{texto}» no es una fecha. Usa \"yyyy-MM-dd\".");
    }

    public override void Write(Utf8JsonWriter escritor, DateOnly valor, JsonSerializerOptions opciones) =>
        escritor.WriteStringValue(valor.ToString(Formato, CultureInfo.InvariantCulture));
}
