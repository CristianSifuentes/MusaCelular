using System.Text.Json.Serialization;
using GraphQL;
using Microsoft.AspNetCore.DataProtection;
using Musa.Api;
using Musa.Catalogo.Grpc;
using Musa.Catalogo.Infrastructure;
using Musa.Clientes;
using Musa.Consultas.Infrastructure;
using Musa.Membrana.Http;
using Musa.Messaging;
using Musa.Notificaciones;
using Musa.Organizacion;
using Musa.Ribosoma;
using Musa.Ventas.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

// El contenedor se valida al arrancar en TODOS los entornos, no solo en Development (lección 4 del curso de Web API):
// ValidateOnBuild resuelve cada registro y falla si falta una dependencia; ValidateScopes impide la dependencia cautiva
// (un servicio Scoped, como un DbContext, atrapado dentro de un Singleton que vive para siempre). Un error de vidas
// rompe el arranque, no la tercera petición en producción.
builder.Host.UseDefaultServiceProvider(o =>
{
    o.ValidateOnBuild = true;
    o.ValidateScopes = true;
});

// ═══ ORGANISMO: une el torrente sanguíneo y las células. Cada célula se registra con UNA línea. ═══
var documentacionErrores = builder.Configuration["Musa:Errores:Documentacion"] ?? ProblemasRfc9457.DocumentacionPorDefecto;
builder.Services.AddProblemDetails(o => o.CustomizeProblemDetails = ctx => ProblemasRfc9457.Completar(ctx, documentacionErrores));   // RFC 9457 (lección 17)
builder.Services.AddExceptionHandler<SistemaInmuneHttp>();     // ninguna excepción sale como 500 sin explicación
builder.Services.AddOpenApi(o => o.AddOperationTransformer<EncabezadosOpenApi>());   // /openapi/v1.json, con las cabeceras del contrato (lección 13)
builder.Services.ConfigureHttpJsonOptions(o =>
{
    o.SerializerOptions.Converters.Add(new JsonStringEnumConverter());
    o.SerializerOptions.Converters.Add(new FechaTolerante());       // DateOnly: acepta fecha u fecha con hora (lección 12)
});
// Data Protection (lección 5): cifra el cursor del ribosoma. Con VARIAS instancias del organismo, todas deben compartir el
// anillo de claves o una no podrá leer lo que firmó otra: Musa:DataProtection:Llaves apunta a una carpeta compartida.
var proteccion = builder.Services.AddDataProtection().SetApplicationName("Musa");
if (builder.Configuration["Musa:DataProtection:Llaves"] is { Length: > 0 } carpetaLlaves)
    proteccion.PersistKeysToFileSystem(new DirectoryInfo(carpetaLlaves));
// Caché de dos niveles (lección 6): HybridCache en memoria y, si hay ConnectionStrings:Redis, Redis como segundo nivel
// compartido por todas las instancias. Sin Redis el organismo funciona igual: solo pierde el nivel compartido.
builder.Services.AddHybridCache();
if (builder.Configuration.GetConnectionString("Redis") is { Length: > 0 } redis)
    builder.Services.AddStackExchangeRedisCache(o => { o.Configuration = redis; o.InstanceName = "musa:"; });
// GraphQL de solo lectura sobre Consultas (lección 18): un BFF que agrega, en UNA consulta, lo que en REST serían tres.
builder.Services.AddGraphQL(g => g.AddSchema<MusaSchema>().AddSystemTextJson().AddGraphTypes(typeof(MusaSchema).Assembly));
builder.Services.AddPoliticaCors(builder.Configuration);        // Musa:Cors:Origenes; vacío = solo el mismo origen (lección 22)
builder.Services.AddLimitesDeUso(builder.Configuration);                            // 429 en lo caro: Dynabook y experimentos (lección 15)
builder.Services.AddApiKeys(builder.Configuration);             // Musa:ApiKeys: los sistemas que llaman operaciones de máquina (lección 14)
builder.Services.AddRibosoma(builder.Configuration);            // Musa:Ribosoma, validado al arrancar (lección 10)
builder.Services.AddBusEnMemoria();                            // el torrente sanguíneo (y el microscopio)

var config = builder.Configuration;                            // ConnectionStrings:Musa o MUSA_CONN
builder.Services.AddOrganizacion(config);                      // procariota: Paises, Sucursales, Empleados
builder.Services.AddClientes(config);                          // procariota: TiposCliente, Clientes
builder.Services.AddCatalogoModule(config);                    // eucariota: Categorias, Productos (Obra)
builder.Services.AddVentasModule(config);                      // eucariota: Pedidos, DetallePedidos
builder.Services.AddNotificaciones();                          // procariota: solo reacciona a hormonas
builder.Services.AddConsultasModule(config);                   // la vista de lectura sobre las 9 tablas (LINQ)

var app = builder.Build();
app.UseMiddleware<RastroMiddleware>();   // primero: hasta un error de otro middleware sale con su id de correlación
app.UseExceptionHandler();
app.UseDefaultFiles();     // «/» → wwwroot/index.html: el ESCRITORIO (Kay, Xerox PARC)
app.UseStaticFiles();
app.UseCors(PoliticaCors.Nombre);   // antes del límite de uso: un preflight no gasta el cupo del Dynabook
app.UseRateLimiter();     // después del enrutamiento implícito: las políticas son por endpoint

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();                    // el documento: /openapi/v1.json
    app.UseSwaggerUI(options =>          // la interfaz: /swagger
    {
        options.SwaggerEndpoint("/openapi/v1.json", "Musa · organismo celular");
        options.DocumentTitle = "Musa · organismo celular";
    });
}

// Cada célula se ve como un grupo (tag) en Swagger y como una ventana en el escritorio.
app.MapOrganizacion();
app.MapClientes();
app.MapCatalogo();
app.MapCatalogoGrpc();     // la membrana de Catálogo por gRPC, para células en otro proceso (lección 19)
app.MapVentas();
app.MapNotificaciones();
app.MapConsultas();
app.MapOrganismo();
// GraphQL sobre HTTP solo usa GET y POST: se declaran para que la función de aptitud de la lección 1 vea su verbo.
app.MapGraphQL<MusaSchema>("/api/graphql").WithMetadata(new HttpMethodMetadata(["GET", "POST"])).WithTags("Célula Consultas · GraphQL");

app.Run();

/// <summary>Visible para WebApplicationFactory&lt;Program&gt; en las pruebas de integración.</summary>
public partial class Program;
