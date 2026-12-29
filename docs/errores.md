# Catálogo de errores

Cada error del organismo es un `ProblemDetails` (RFC 9457) con su **código de negocio**. El cliente debe decidir por `codigo` (o por `type`), nunca por el texto de `detail`, que puede cambiar.

```json
{
  "type": "https://github.com/CristianSifuentes/MusaCelular/blob/main/docs/errores.md#obra.stockinsuficiente",
  "title": "Obra.StockInsuficiente",
  "status": 409,
  "detail": "La obra 14 no tiene stock suficiente: se pidieron 999 y hay 12.",
  "instance": "/api/pedidos",
  "codigo": "Obra.StockInsuficiente",
  "traceId": "00-…",
  "correlacionId": "caja-7.turno-noche"
}
```

Un código nuevo se agrega al final de esta tabla; un código existente no cambia de significado. `ErroresTests` falla si el código fuente usa un código que no está aquí.

| Código | HTTP | Qué significa | Qué hacer |
|---|---|---|---|
| <a id="apikey.falta"></a>`ApiKey.Falta` | 401 | Una operación de máquina llegó sin `X-Api-Key`. | Manda la clave del sistema (lección 14). |
| <a id="apikey.invalida"></a>`ApiKey.Invalida` | 401 | La `X-Api-Key` no corresponde a ningún sistema. | Revisa la clave; si se rotó, usa la nueva. |
| <a id="argumento.fueraderango"></a>`Argumento.FueraDeRango` | 400 | Un parámetro está fuera de su rango (p. ej. mes 13). | Corrige el valor. |
| <a id="base.check"></a>`Base.Check` | 400 | La base rechazó un valor por una regla `CHECK` (precio o stock negativo…). | Corrige el valor; el detalle nombra la regla. |
| <a id="base.duplicado"></a>`Base.Duplicado` | 409 | Ya existe una fila con ese valor único (código, email). | Usa otro valor o busca la fila existente. |
| <a id="base.enuso"></a>`Base.EnUso` | 409 | No se puede borrar: otras filas la referencian (FK). | Borra o reasigna primero las filas que dependen de ella. |
| <a id="base.inalcanzable"></a>`Base.Inalcanzable` | 503 | La base Musa no responde. | Reintenta más tarde; en desarrollo, levanta el contenedor y define `MUSA_CONN`. |
| <a id="base.referenciainexistente"></a>`Base.ReferenciaInexistente` | 409 | Una referencia apunta a una fila que no existe (cliente, sucursal, categoría). | Corrige el id referenciado. |
| <a id="base.requerido"></a>`Base.Requerido` | 400 | Falta un valor obligatorio (`NOT NULL`). | Envía el campo. |
| <a id="csv.codigorepetido"></a>`Csv.CodigoRepetido` | 400 | El CSV a importar repite un código de producto. | Deja una sola fila por código. |
| <a id="csv.encabezado"></a>`Csv.Encabezado` | 400 | La primera línea del CSV no es la esperada. | Usa `CodigoProducto,NombreProducto,CategoriaID,Precio,Stock`. |
| <a id="csv.fila"></a>`Csv.Fila` | 400 | Una línea del CSV no tiene el formato esperado. | Corrige la línea indicada. |
| <a id="ejercicio.escribe"></a>`Ejercicio.Escribe` | 409 | El ejercicio pedido al Dynabook modifica la base. | Usa el caso de uso que indica el detalle. |
| <a id="ejercicio.noexiste"></a>`Ejercicio.NoExiste` | 404 | No hay un ejercicio con ese número. | Usa un número entre 1 y 100. |
| <a id="ejercicio.sinsqlunico"></a>`Ejercicio.SinSqlUnico` | 404 | El ejercicio no tiene un único SQL (es híbrido o nativo). | Córrelo para ver todos los comandos. |
| <a id="idempotencia.claveinvalida"></a>`Idempotencia.ClaveInvalida` | 400 | La `Idempotency-Key` supera los 100 caracteres. | Usa una clave más corta (p. ej. un GUID). |
| <a id="obra.cantidadinvalida"></a>`Obra.CantidadInvalida` | 400 | La cantidad pedida no es mayor que 0. | Envía una cantidad positiva. |
| <a id="obra.codigovacio"></a>`Obra.CodigoVacio` | 400 | La obra no tiene código. | Envía un código (PINT-001…). |
| <a id="obra.nodisponible"></a>`Obra.NoDisponible` | 409 | La obra está retirada de la venta. | Elige otra obra o reactívala. |
| <a id="obra.noencontrada"></a>`Obra.NoEncontrada` | 404 | No existe una obra con ese id. | Corrige el id. |
| <a id="obra.nombrevacio"></a>`Obra.NombreVacio` | 400 | La obra no tiene nombre. | Envía un nombre. |
| <a id="obra.precionegativo"></a>`Obra.PrecioNegativo` | 400 | El precio es negativo. | Envía un precio de 0 o más. |
| <a id="obra.stockinsuficiente"></a>`Obra.StockInsuficiente` | 409 | No hay stock para la cantidad pedida. | Pide menos unidades o espera la reposición. |
| <a id="obra.stocknegativo"></a>`Obra.StockNegativo` | 400 | El stock quedaría negativo. | Envía un stock de 0 o más. |
| <a id="pedido.acciondesconocida"></a>`Pedido.AccionDesconocida` | 400 | La acción del pedido no es `enviar`, `completar` ni `cancelar`. | Usa una de las tres. |
| <a id="pedido.cantidadinvalida"></a>`Pedido.CantidadInvalida` | 400 | Una línea del pedido tiene cantidad 0 o negativa. | Envía cantidades positivas. |
| <a id="pedido.noencontrado"></a>`Pedido.NoEncontrado` | 404 | No existe un pedido con ese id. | Corrige el id. |
| <a id="pedido.productorepetido"></a>`Pedido.ProductoRepetido` | 400 | La misma obra aparece dos veces en el pedido. | Junta las cantidades en una sola línea. |
| <a id="pedido.sinlineas"></a>`Pedido.SinLineas` | 400 | El pedido no tiene líneas. | Agrega al menos una obra. |
| <a id="pedido.transicioninvalida"></a>`Pedido.TransicionInvalida` | 409 | El estado actual no admite esa acción (p. ej. completar un pedido cancelado). | Consulta el estado y elige una acción válida. |
| <a id="pedido.yaconfirmado"></a>`Pedido.YaConfirmado` | 409 | El pedido ya fue confirmado y no admite líneas nuevas. | Crea otro pedido. |
| <a id="precios.porcentajeinvalido"></a>`Precios.PorcentajeInvalido` | 400 | El porcentaje no está entre -100 (exclusivo) y 1000. | Corrige el porcentaje. |
| <a id="ribosoma.cuerpoinvalido"></a>`Ribosoma.CuerpoInvalido` | 400 | El cuerpo no es un JSON válido para el recurso. | Revisa `/_esquema` del recurso. |
| <a id="ribosoma.cursorinvalido"></a>`Ribosoma.CursorInvalido` | 400 | El cursor no es válido (alterado, vencido o de otra instalación). | Pide la primera página de nuevo y usa el `siguiente` tal cual. |
| <a id="ribosoma.ordeninvalido"></a>`Ribosoma.OrdenInvalido` | 400 | No se puede ordenar por esa columna. | Usa una columna con `ordenable: true` en `/_esquema`. |
| <a id="uso.limite"></a>`Uso.Limite` | 429 | Demasiadas peticiones a una operación costosa. | Espera lo que indica `Retry-After`. |
