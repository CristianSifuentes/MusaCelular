using System.Diagnostics;
using System.Text.RegularExpressions;

namespace Musa.Api;

/// <summary>
/// MIDDLEWARE (lección 7 del curso de Web API): lo que vale para TODA petición, antes de saber qué endpoint la atiende.
///
/// El id de correlación es el rastro de una petición por el organismo: si quien llama manda X-Correlation-Id, se respeta
/// (así una petición se sigue a través de varios servicios); si no, se usa el TraceId de la actividad actual. Vuelve en la
/// respuesta (también en los errores) y va en el scope de cada log. Cuando una célula se mude a otro proceso, el mismo id
/// la une a la conversación.
/// </summary>
internal sealed partial class RastroMiddleware(RequestDelegate siguiente, ILogger<RastroMiddleware> log)
{
    public const string Encabezado = "X-Correlation-Id";
    public const string Clave = "Musa.CorrelacionId";

    // Solo se acepta un id «limpio»: un encabezado es texto que controla el cliente y termina en los logs (inyección de logs).
    [GeneratedRegex("^[A-Za-z0-9._-]{1,64}$")]
    private static partial Regex IdValido();

    public async Task InvokeAsync(HttpContext http)
    {
        var entrante = http.Request.Headers[Encabezado].ToString();
        var id = IdValido().IsMatch(entrante) ? entrante : Activity.Current?.TraceId.ToString() ?? http.TraceIdentifier;
        http.Items[Clave] = id;
        http.Response.OnStarting(() => { http.Response.Headers[Encabezado] = id; return Task.CompletedTask; });
        using (log.BeginScope(new Dictionary<string, object> { ["CorrelacionId"] = id }))
            await siguiente(http);
    }
}
