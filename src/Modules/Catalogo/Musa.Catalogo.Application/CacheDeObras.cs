using Microsoft.Extensions.Caching.Hybrid;

namespace Musa.Catalogo.Application;

/// <summary>
/// La caché de la MEMBRANA de Catálogo (lección 6 del curso de Web API): lo que otras células leen muchas veces y cambia poco.
///
/// HybridCache junta los dos niveles que la lección arma a mano: memoria del proceso (L1, rapidísima) y, si hay Redis,
/// una caché distribuida (L2) que comparten todas las instancias del organismo. Además evita la ESTAMPIDA: si 100 peticiones
/// piden la obra 21 a la vez y no está, solo una va a la base y las otras esperan su resultado.
///
/// Lo que NUNCA pasa por aquí: la reserva de stock. Vender necesita el dato de la base en ese instante (ejercicio 95);
/// una caché solo sirve a las lecturas.
/// </summary>
public static class CacheDeObras
{
    /// <summary>Etiqueta común: un cambio masivo (subir precios, importar) invalida todas las obras de un golpe.</summary>
    public const string Etiqueta = "catalogo:obras";

    public static readonly HybridCacheEntryOptions Opciones = new()
    {
        Expiration = TimeSpan.FromMinutes(5),             // L2 (Redis): el tope si alguien cambia la base por fuera del organismo
        LocalCacheExpiration = TimeSpan.FromSeconds(30),  // L1: corto, porque HybridCache no avisa a las OTRAS instancias al invalidar
    };

    public static string Clave(int productoId) => $"catalogo:obra:{productoId}";

    public static ValueTask InvalidarAsync(HybridCache cache, int productoId, CancellationToken ct) => cache.RemoveAsync(Clave(productoId), ct);

    public static ValueTask InvalidarTodasAsync(HybridCache cache, CancellationToken ct) => cache.RemoveByTagAsync(Etiqueta, ct);
}

/// <summary>Lo que se guarda: un DTO plano y serializable (en Redis viaja como JSON), nunca la entidad Obra.</summary>
internal sealed record ObraCacheada(int ProductoId, string Nombre, decimal Precio, bool Activa);
