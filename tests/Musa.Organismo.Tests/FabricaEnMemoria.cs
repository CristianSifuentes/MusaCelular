using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Musa.Organismo.Tests;

/// <summary>
/// El organismo SIN base, aunque la máquina tenga MUSA_CONN: la configuración de la prueba se agrega al final y gana
/// (lección 9). Catálogo y Ventas usan sus adaptadores en memoria; lo que necesita la base responde 503.
/// </summary>
public sealed class FabricaEnMemoria : WebApplicationFactory<Program>
{
    // UseSetting y no ConfigureAppConfiguration: Program.cs decide el modo AL REGISTRAR las células, y en el hosting mínimo
    // solo los settings del host llegan a builder.Configuration a tiempo; ConfigureAppConfiguration se aplica después.
    protected override void ConfigureWebHost(IWebHostBuilder builder) => builder
        .UseSetting("ConnectionStrings:Musa", "")
        .UseSetting("MUSA_CONN", "");
}
