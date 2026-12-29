using Microsoft.Extensions.Configuration;

namespace Musa.Persistencia;

/// <summary>
/// De dónde sale la cadena de conexión: ConnectionStrings:Musa o la clave MUSA_CONN. Nunca del código.
///
/// Todo pasa por IConfiguration (lección 9 del curso de Web API): una variable de entorno es solo un proveedor más, junto a
/// appsettings.json, appsettings.{Entorno}.json y user-secrets. Antes se leía con Environment.GetEnvironmentVariable, y eso
/// esquivaba el sistema de configuración: una prueba no podía decir «este organismo, sin base».
///
/// Una cadena vacía cuenta como «sin base»: así, quien arma la configuración (una prueba, un entorno) puede apagarla
/// explícitamente aunque la máquina tenga MUSA_CONN definida.
/// </summary>
public static class CadenaMusa
{
    public const string Clave = "MUSA_CONN";

    public static string? Resolver(IConfiguration configuracion)
    {
        var cadena = configuracion.GetConnectionString("Musa") ?? configuracion[Clave];
        return string.IsNullOrWhiteSpace(cadena) ? null : cadena;
    }
}
