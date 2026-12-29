# El curso de Web API de NetMentor, aplicado al organismo

Cada lección del [curso de Web API de NetMentor](https://www.netmentor.es/curso/programacion-web-csharp) (23 lecciones) entra al organismo como **un commit atómico** en la rama `features/curso-web-api`. El curso enseña la técnica; aquí se decide **en qué célula vive** y **cómo ayuda a que Musa evolucione y escale sin reescribirse**.

## La brújula: la célula de Alan Kay

Kay, licenciado en matemáticas y biología molecular, pensó el software como un organismo, no como un reloj:

| Idea de Kay | Cómo la usa cada commit |
|---|---|
| **Unidades autónomas, no engranajes** | Cada técnica nueva se instala en una célula o en un building block, nunca en una pieza que todas tengan que conocer |
| **Encapsulamiento** | La célula decide qué expone: DTOs y hormonas por la membrana, nunca entidades ni datos sensibles |
| **Paso de mensajes** | Cuando algo cambia, se avisa con una hormona; nadie toca el citoplasma de otra célula |
| **Reagruparse sin colapsar** | Cada cambio es **aditivo y compatible**: lo que ya funcionaba sigue funcionando, y una función de aptitud lo vigila |

Por eso, cuando una lección choca con la visión, gana la visión. Por ejemplo, la lección 8 recomienda controladores para aplicaciones grandes; aquí seguimos con Minimal APIs porque cada célula registra **sus** endpoints con un método de extensión, que es lo que la lección 23 (2026) termina defendiendo.

## Las lecciones y su commit

| # | Lección | Qué cambió en el organismo | Por qué ayuda a evolucionar |
|---|---|---|---|
| 1 | API REST en C# | Función de aptitud del contrato HTTP: toda ruta vive bajo `/api`, en minúsculas, con su verbo, y ninguna se repite | Una ruta nueva que rompa la convención falla en las pruebas, no en producción |
| 2 | DTO vs entidad | Ley 5 como prueba: ningún caso de uso devuelve una entidad del dominio, las membranas (`*.Contracts`) no referencian `*.Domain` y sus contratos son records sellados e inmutables | El contrato se separa de las tablas. La lección propone versionar por URL (v1, v2); aquí se versiona solo ante un cambio incompatible: agregar un campo opcional al final de un record no rompe a nadie |
| 3 | Estructura de una aplicación | `Directory.Packages.props`: gestión central de las versiones de NuGet. Los `.csproj` dicen *qué* paquete usan; un solo archivo dice *con qué versión* (decisión D7) | Dos células no pueden quedar con versiones distintas del mismo paquete, y subir EF Core es cambiar una línea. Lo común ya vivía en `Directory.Build.props` (el `GlobalSettings.msbuild` de la lección), sin fijar `LangVersion`, que es la trampa que advierte el curso |
| 4 | Inyección de dependencias | `ValidateOnBuild` y `ValidateScopes` en todos los entornos, y una prueba que arranca el organismo en `Production` y comprueba las vidas: el bus es Singleton, la membrana de Catálogo es Scoped (una por petición) | Una dependencia cautiva (un `DbContext` atrapado en un Singleton) rompe el arranque, no la tercera petición en producción |
| 5 | Encriptar información sensible | El cursor del ribosoma se cifra y firma con `IDataProtector` (propósito `Musa.Ribosoma.Cursor.v1`). Antes era Base64: `VmFyZ2FzHzYw` se leía «Vargas · 60», el apellido de un cliente en la URL. `Musa:DataProtection:Llaves` apunta al anillo de claves compartido | Con varias instancias, todas leen los cursores de todas si comparten el anillo (la trampa de la lección: sin persistir las claves, nada se descifra tras un despliegue). No se cifran columnas: la base la comparten los ejercicios de SQL y un valor cifrado deja de ser buscable |
| 6 | Caché distribuida con Redis | `HybridCache` en la membrana de Catálogo (`ObtenerObraAsync`): memoria del proceso (30 s) y, si existe `ConnectionStrings:Redis`, Redis como segundo nivel (5 min). Cada caso de uso que cambia una obra la invalida; los cambios masivos (subir precios, importar) invalidan por etiqueta. Una prueba comprueba que tras cambiar un precio no se sirve el viejo | Con varias instancias, Redis evita que cada una vaya a la base por la misma obra, y `HybridCache` frena la estampida: 100 peticiones simultáneas por una obra que no está producen una sola consulta. La reserva de stock nunca pasa por la caché |
| 7 | Middlewares y filtros | **Middleware** `RastroMiddleware`: todo pasa con un `X-Correlation-Id` (el que llega, si es limpio, o el `TraceId`), que vuelve en la respuesta, incluso en errores, y va en el scope de los logs. **Filtro** `IdempotenciaFilter`, solo en `POST /api/pedidos`: con `Idempotency-Key`, un reintento devuelve la misma respuesta y no crea otro pedido | El middleware sirve para lo que vale en toda petición; el filtro, para lo que necesita ver el resultado de un endpoint. Con muchos clientes que reintentan, la idempotencia evita pedidos y descuentos de stock duplicados; con Redis, la garantía vale entre instancias |
| 8 | Minimal APIs | Catálogo, Ventas y Notificaciones registran **sus** endpoints (`CatalogoEndpoints`, `VentasEndpoints`, `NotificacionesEndpoints`), como ya hacían Organización y Clientes. Nuevo building block `Musa.Membrana.Http` con `ResultadosHttp` (Result → ProblemDetails) y el filtro de idempotencia. `Musa.Api` ya no conoce handlers ni cuerpos de ninguna célula | La lección teme el `Program.cs` gigante; el riesgo real era que el organismo conociera el citoplasma de cada célula. Ahora mover una célula a otro proceso es llevarse su proyecto: sus endpoints van con ella. Las rutas no cambiaron, y la función de aptitud de la lección 1 lo comprobó |
