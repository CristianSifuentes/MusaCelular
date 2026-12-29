using Musa.Membrana.Http;

namespace Musa.Api;

/// <summary>Los orígenes del navegador que pueden llamar al organismo (Musa:Cors:Origenes). Vacío: solo el mismo origen.</summary>
internal sealed class CorsOpciones
{
    public const string Seccion = "Musa:Cors";
    public List<string> Origenes { get; set; } = [];

    /// <summary>Un origen es esquema + dominio + puerto, sin ruta (lección 22). «*» no: la lista es explícita.</summary>
    public bool SonValidos() => Origenes.All(o => o != "*"
        && Uri.TryCreate(o, UriKind.Absolute, out var u) && u.Scheme is "http" or "https" && u.AbsolutePath == "/" && !o.EndsWith('/'));
}

/// <summary>
/// CORS (lección 22 del curso de Web API). Lo aplica el NAVEGADOR y lo configura el servidor; no protege de curl ni de otro
/// servidor, y no reemplaza la autenticación. Sirve para decidir qué páginas de OTRO origen pueden leer las respuestas.
///
/// Hoy el escritorio vive en el mismo origen y no lo necesita. Cuando Musa crezca (una tienda en otro dominio, un panel), sus
/// orígenes se agregan a la configuración, sin desplegar código. La política:
///   · Orígenes explícitos, nunca «*», y sin credenciales (el organismo no usa cookies; AllowAnyOrigin + AllowCredentials
///     tampoco es válido en ASP.NET Core, la trampa que la lección no menciona).
///   · Solo las cabeceras del contrato público. X-Api-Key NO: las operaciones de máquina no se llaman desde un navegador.
///   · Se exponen las cabeceras que el cliente necesita LEER (por defecto el navegador las esconde).
///   · El preflight (OPTIONS) se recuerda 10 minutos.
/// </summary>
internal static class PoliticaCors
{
    public const string Nombre = "musa-navegador";

    public static IServiceCollection AddPoliticaCors(this IServiceCollection services, IConfiguration configuracion)
    {
        services.AddOptions<CorsOpciones>().Bind(configuracion.GetSection(CorsOpciones.Seccion))
                .Validate(o => o.SonValidos(), "Cada origen de Musa:Cors:Origenes debe ser http(s)://dominio[:puerto], sin ruta ni «*».")
                .ValidateOnStart();
        var origenes = configuracion.GetSection(CorsOpciones.Seccion).Get<CorsOpciones>()?.Origenes ?? [];
        return services.AddCors(o => o.AddPolicy(Nombre, p => p
            .WithOrigins([.. origenes])
            .WithMethods("GET", "POST", "PUT", "DELETE")
            .WithHeaders("Content-Type", IdempotenciaFilter.Encabezado, RastroMiddleware.Encabezado)
            .WithExposedHeaders(RastroMiddleware.Encabezado, "Location", "Retry-After", "Deprecation", "Link", "Idempotency-Replayed")
            .SetPreflightMaxAge(TimeSpan.FromMinutes(10))));
    }
}
