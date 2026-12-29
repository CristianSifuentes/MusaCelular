using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace Musa.Notificaciones;

/// <summary>La membrana HTTP de Notificaciones (lección 8): la célula registra su único endpoint de lectura.</summary>
public static class NotificacionesEndpoints
{
    public static IEndpointRouteBuilder MapNotificaciones(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/notificaciones/auditoria-precios", (BitacoraDePrecios bitacora) => bitacora.Entradas)
           .WithTags("Célula Notificaciones")
           .WithSummary("Ejercicio 74: la auditoría de precios, armada con la hormona PrecioActualizado");
        return app;
    }
}
