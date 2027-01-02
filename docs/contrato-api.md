# Contrato de la API `/api/v1`

Fuente única para backend y frontend. Si algo cambia, se cambia primero aquí. Reglas RN-xx e historias HU-xx: `01-especificacion-funcional.md`.

**Implementado en el esqueleto:** §2 (autenticación) y `/health`. El resto lo implementa dev-backend.

## 1. Convenciones

- Base: `/api/v1`. El navegador llama siempre al **mismo origen** (proxy de `ng serve` o nginx); no hay CORS en desarrollo.
- JSON con propiedades `camelCase`. Los campos marcados `?` pueden ser `null`; en respuestas **siempre están presentes** (con `null`), en peticiones pueden omitirse.
- Tipos: `uuid` (string), `money` (number, máximo 2 decimales), `rate` (number fraccionario: 0.15 = 15 %), `date` (`"yyyy-MM-dd"`, fecha de negocio), `datetime` (ISO 8601 UTC, `"2026-12-20T15:04:05Z"`), `int`, `bool`, `string`.
- Enums como **string**, exactamente con estos valores:

| Enum | Valores |
|---|---|
| `Modalidad` | `Diario`, `Semanal`, `Mensual`, `FechaLibre` |
| `ReglaMensual` | `DiaFijo`, `FinDeMes` |
| `TipoInteres` | `Tasa`, `SinInteres`, `Manual` |
| `FormaPagoCapital` | `Repartido`, `AlFinal` |
| `EstadoPrestamo` | `Activo`, `Prorrogado`, `Cancelado`, `Renovado`, `Anulado` |
| `EstadoCuota` | `Pendiente`, `Parcial`, `Pagada`, `Prorrogada`, `Anulada` |
| `MedioPago` | `Efectivo`, `Yape`, `Plin`, `Transferencia`, `Otro`, `LiquidacionRenovacion` (solo lo asigna el servidor) |
| `TipoPago` | `Normal`, `SoloInteres`, `LiquidacionRenovacion`, `LiquidacionAnticipada` |
| `CalculoInteres` | `MesCompleto`, `PorDias` |
| `TipoMensaje` | `ProximoAVencer`, `VenceHoy`, `Vencido` |
| `TipoEvento` | `Creado`, `PagoRegistrado`, `PagoAnulado`, `Prorrogado`, `Renovado`, `FechaCorregida`, `ContratoGenerado`, `ContratoAdjuntado`, `RecordatorioAbierto`, `Cancelado`, `Anulado` |

- Autenticación: `Authorization: Bearer <accessToken>` en todo salvo `/auth/acceso`, `/auth/google`, `/auth/registro`, `/auth/login`, `/auth/refresh`, `/auth/logout` y `/health`. `/resumen-diario` usa su propio token (§10).
- **Aislamiento (RN-01):** un id inexistente o de otro tenant devuelve siempre `404 no_encontrado`. El cliente nunca envía `tenantId`.
- **Sin datos personales en URLs:** las búsquedas por nombre, DNI o teléfono van en el cuerpo de un `POST`.
- Paginación: `page` (int, desde 1, defecto 1), `pageSize` (int, 1–100, defecto 20). Respuesta `Paginado<T>` = `{ "items": T[], "page": int, "pageSize": int, "total": int }`.
- Cabecera `X-Correlation-Id`: opcional en la petición (`[A-Za-z0-9-]{1,64}`); siempre presente en la respuesta.

### 1.1 Errores (RFC 7807, `application/problem+json`)

```json
{
  "type": "https://prestamos.local/errores/validacion",
  "title": "Datos no válidos",
  "status": 400,
  "detail": "Revise los campos indicados.",
  "instance": "/api/v1/clientes",
  "code": "validacion",
  "correlationId": "0f1c...",
  "errors": { "dni": ["El DNI debe tener 8 dígitos."], "nuevo.capital": ["Debe ser mayor a 0."] }
}
```

El frontend decide por `code`; `detail` es texto en español apto para mostrar. `errors` solo en `validacion` (claves = ruta camelCase del campo). JSON mal formado, tipo erróneo o enum desconocido → `400 validacion`.

| HTTP | `code` | Cuándo |
|---|---|---|
| 400 | `validacion` | Formato/campos |
| 401 | `no_autenticado` | Falta access token o venció |
| 401 | `credenciales_invalidas` | Login fallido o cuenta bloqueada (mismo mensaje) |
| 401 | `sesion_invalida` | Refresh token ausente, vencido o revocado |
| 403 | `prohibido` | Sin permiso o tenant suspendido |
| 404 | `no_encontrado` | |
| 409 | `concurrencia` | `version` desactualizada: recargar y reintentar |
| 409 | `idempotencia_conflicto` | Misma `idempotencyKey` con datos distintos |
| 409 | `email_en_uso`, `dni_duplicado` | |
| 413 | `archivo_muy_grande` | > 10 MB |
| 415 | `tipo_no_permitido` | No es PDF/JPG/PNG/WEBP según su contenido |
| 422 | `redondeo_invalido` | RN-04: última cuota ≤ 0. Extensión `sugerencia`: string |
| 422 | `tasa_no_disponible` | La tasa no está en la configuración |
| 422 | `cliente_inactivo` | No se crean ni renuevan préstamos de clientes inactivos |
| 422 | `prestamo_anulado` | No se genera contrato de un préstamo anulado |
| 422 | `pago_excede_saldo` | Extensión `saldoPendiente`: money |
| 422 | `prestamo_no_vigente` | La operación exige estado `Activo`/`Prorrogado` |
| 422 | `prestamo_con_pagos` | No se anula un préstamo con pagos válidos |
| 422 | `pago_no_anulable` | Ya anulado, liquidación por renovación, o préstamo `Renovado`/`Anulado` |
| 422 | `prorroga_con_pagos_posteriores` | Anular un `SoloInteres` cuya cuota nueva ya tiene pagos o hubo otra prórroga; o anular un pago normal aplicado a una cuota `Prorrogada` |
| 422 | `prorroga_no_disponible` | RN-08 |
| 422 | `liquidacion_no_disponible` | Pago total anticipado en un préstamo sin capital al final (RN-15) |
| 422 | `fecha_no_editable` | Prórroga: fecha nueva solo editable en `FechaLibre` |
| 422 | `renovacion_efectivo_insuficiente` | RN-09. Extensión `saldoADescontar`: money |
| 422 | `cuota_no_corregible`, `cuota_sin_saldo` | |
| 429 | `demasiadas_peticiones` | Cabecera `Retry-After` |
| 500 | `error_interno` | Sin detalles internos |

### 1.2 Concurrencia e idempotencia

- `PrestamoDetalle.version` (string opaco, base64 del `rowversion`). **Toda** escritura sobre un préstamo existente (pago, anulación, prórroga, renovación, corrección de fecha, anular préstamo) lleva `version` en el cuerpo. Si no coincide → `409 concurrencia`. Cualquier cambio en cuotas o pagos cambia la `version`. Los archivos de contrato y los recordatorios no la exigen.
- `idempotencyKey` (uuid, obligatorio) en: registrar pago, pago total anticipado, prórroga y renovación. El frontend genera una al abrir el formulario y la **reutiliza en los reintentos** del mismo envío. Reintento con los mismos datos → `200` con el resultado de la operación original (estado actual del préstamo), aunque la `version` enviada ya sea antigua. La primera vez → `201`.

## 2. Autenticación (HU de registro, 3.1.1)

`Usuario` = `{ id: uuid, email: string, nombre: string, rol: "Administrador", tenantId: uuid, tenantNombre: string }`

`AuthResponse` = `{ accessToken: string, expiraEn: datetime, usuario: Usuario }`

El refresh token viaja en la cookie `prestamos_refresh` (HttpOnly, SameSite=Strict, `Path=/api/v1/auth`, 14 días, rotativo). El access token dura 15 minutos y el frontend lo guarda **solo en memoria**. El frontend debe tener **un único refresh en curso** a la vez.

| Método y ruta | Cuerpo | Respuesta |
|---|---|---|
| `POST /auth/registro` | `{ nombreNegocio: string(2–150), nombre: string(2–100), email: string, password: string(≥10, mayúscula, minúscula y número) }` | `201 AuthResponse` + cookie. `409 email_en_uso` |
| `POST /auth/login` | `{ email, password }` | `200 AuthResponse` + cookie. `401 credenciales_invalidas`, `429` |
| `GET /auth/acceso` | — | `200 { googleClientId: string \| null, conContrasena: bool }` |
| `POST /auth/google` | `{ credential: string, nombreNegocio?: string(2–150) }` (`credential` = ID token de Google) | `200 AuthResponse` + cookie. `401 google_invalido`, `409 registro_requerido` (primer ingreso sin `nombreNegocio`), `409 vinculacion_no_disponible`, `429` |
| `POST /auth/refresh` | — (cookie) | `200 AuthResponse` + cookie nueva. `401 sesion_invalida` |
| `POST /auth/logout` | — (cookie) | `204`, borra la cookie |
| `GET /auth/yo` | — | `200 Usuario` |

**Google.** Solo se toman `sub`, correo y nombre; el correo debe estar verificado. Si el correo ya tiene una cuenta con contraseña y Google administra ese correo (Gmail o Workspace), se vincula y se retiran la contraseña, las sesiones y los tokens de API anteriores. `/auth/registro` y `/auth/login` no existen si `Auth:PasswordEnabled=false`.

Bloqueo: 5 intentos fallidos → 15 minutos. Rate limit de registro y login: 10 peticiones/minuto por IP (configurable); `refresh` y `logout`: 120. Con sesión iniciada: 600 peticiones/minuto por negocio y, dentro de ellas, 20 para generar contratos, vistas previas y Excel. Al superarlos, `429`.

`GET /health` (vivo) y `GET /health/ready` (incluye base de datos): anónimos, texto `Healthy`/`Unhealthy`, `200`/`503`. OpenAPI: `GET /openapi/v1.json` solo en desarrollo.

## 3. Configuración y plantillas de mensajes (HU-11)

`Configuracion`:

| Campo | Tipo | Reglas |
|---|---|---|
| `nombreNegocio` | string | 2–150 |
| `tasasDisponibles` | rate[] | 1–10 valores distintos, 0 < t ≤ 10; se devuelven ordenados. Defecto `[0.10,0.15,0.20]` |
| `pasoRedondeo` | number | `0.01`, `0.10`, `0.50` o `1.00` |
| `zonaHoraria` | string | IANA válida. Defecto `America/Lima` |
| `periodoProrrogaFechaLibreMeses` | int | 1–12, defecto 1 |
| `diasAvisoPrevio` | int | 0–30, defecto 1 |
| `prestamistaNombre` | string? | ≤150 |
| `prestamistaDni` | string? | 8 dígitos |
| `prestamistaDireccion` | string? | ≤250 |

- `GET /configuracion` → `200 Configuracion`
- `PUT /configuracion` (cuerpo `Configuracion` completo) → `200 Configuracion`

`PlantillaMensaje` = `{ tipo: TipoMensaje, contenido: string(1–1000), esPredeterminada: bool }`

- `GET /plantillas-mensaje` → `200 PlantillaMensaje[]` (siempre 3, en el orden del enum)
- `PUT /plantillas-mensaje/{tipo}` `{ contenido }` → `200 PlantillaMensaje`
- `POST /plantillas-mensaje/{tipo}/restaurar` → `200 PlantillaMensaje`

Marcadores de mensajes (RN-12): `{{Cliente.Nombre}}` (nombres y apellidos), `{{Cuota.Monto}}`, `{{Cuota.Saldo}}`, `{{Cuota.Fecha}}`, `{{Cuota.Numero}}`, `{{Prestamo.NumeroCuotas}}`, `{{Prestamo.SaldoTotal}}`, `{{DiasAtraso}}`. Importes como `1,234.56` (sin `S/`), fechas `dd/MM/yyyy`. Un marcador desconocido → `400 validacion` en `contenido`.

## 4. Clientes (HU-02, HU-08, HU-14)

`ClienteInput`:

| Campo | Tipo | Reglas |
|---|---|---|
| `nombres`, `apellidos` | string | requeridos, ≤100 |
| `dni` | string? | exactamente 8 dígitos; único por tenant |
| `telefono` | string | requerido. Se aceptan espacios, guiones y `+`; válido: 9 dígitos que empiezan en 9, con o sin `51`. Se guarda y devuelve `51XXXXXXXXX` |
| `direccion`, `referencia` | string? | ≤250 |
| `notas` | string? | ≤1000 |

`Cliente` = `ClienteInput` + `{ id: uuid, nombreCompleto: string, activo: bool, creadoEn: datetime }`

`ClienteResumen` = `{ id, nombres, apellidos, nombreCompleto, dni?, telefono, activo, prestamosVigentes: int, saldoPendiente: money, estaAtrasado: bool }`

`ClienteDetalle` = `Cliente` + `{ totales: { prestamosVigentes: int, prestamosTotales: int, saldoPendiente: money, capitalPendiente: money, montoVencido: money }, prestamos: PrestamoResumen[] }` (vigentes primero, luego por `fechaEntrega` descendente).

| Método y ruta | Cuerpo | Respuesta |
|---|---|---|
| `POST /clientes/buscar` | `{ texto?: string, activo?: bool, page?: int, pageSize?: int }` | `200 Paginado<ClienteResumen>` ordenado por apellidos, nombres. `texto` vacío = todos; busca por nombre/apellido (sin distinguir mayúsculas ni tildes), DNI o teléfono (contiene). `activo` `null` = todos |
| `POST /clientes` | `ClienteInput` | `201 Cliente`. `409 dni_duplicado` |
| `GET /clientes/{id}` | | `200 ClienteDetalle` |
| `PUT /clientes/{id}` | `ClienteInput` | `200 Cliente`. `409 dni_duplicado` |
| `POST /clientes/{id}/desactivar` | | `200 Cliente` |
| `POST /clientes/{id}/activar` | | `200 Cliente` |

No existe borrado de clientes: solo desactivar/activar (RN-13).

## 5. Préstamos (HU-03, HU-08)

### 5.1 `CondicionesPrestamo` (entrada de creación, vista previa y renovación)

| Campo | Tipo | Reglas |
|---|---|---|
| `capital` | money | > 0, ≤ 10 000 000 |
| `tipoInteres` | TipoInteres | |
| `tasaInteres` | rate? | obligatorio si `Tasa` (debe estar en `tasasDisponibles`); si no, `null` |
| `totalManual` | money? | obligatorio si `Manual`, ≥ `capital`; si no, `null` |
| `modalidad` | Modalidad | |
| `reglaMensual` | ReglaMensual? | obligatorio si `Mensual`; si no, `null` |
| `diaPagoMensual` | int? | 1–31, obligatorio si `DiaFijo`; si no, `null` |
| `numeroCuotas` | int | 1–730; `FechaLibre` = 1 |
| `montoCuotaManual` | money? | > 0; opcional y solo con `Manual`; si no, `null` |
| `formaPagoCapital` | FormaPagoCapital? | opcional; `null` u omitido = `Repartido`. `AlFinal` (RN-15) solo con `Mensual`, `Tasa` y `numeroCuotas` ≥ 2; si no, `400 validacion` en `formaPagoCapital` o `numeroCuotas` |
| `fechaEntrega` | date | no futura (≤ hoy del tenant) |
| `fechaPrimeraCuota` | date? | `FechaLibre`: obligatoria y > `fechaEntrega`. Resto: ≥ `fechaEntrega`; `null` = valor por defecto (RN-02) |
| `notas` | string? | ≤1000 |

En `Mensual` el servidor ajusta `fechaPrimeraCuota` al día fijo / fin de mes **del mismo mes** de la fecha enviada y devuelve la fecha efectiva. Defecto mensual: la regla aplicada al mes siguiente al de `fechaEntrega`.

Con `formaPagoCapital` = `AlFinal`, `tasaInteres` es la tasa **por mes**: cada cuota lleva interés = capital × tasa (redondeado hacia arriba al paso) y la última además todo el capital; `montoCuota` es el interés mensual y `montoUltimaCuota` interés + capital. En los marcadores del contrato, `{{Prestamo.TasaInteres}}` dice `20% mensual`, `{{Prestamo.Modalidad}}` `Mensual (solo interés; capital al final)` y `{{Prestamo.MontoCuota}}` `20.00 (la última, S/ 120.00)`.

`CronogramaPreview` = `{ capital: money, interesTotal: money, total: money, pasoRedondeo: number, numeroCuotas: int, montoCuota: money, montoUltimaCuota: money, fechaPrimeraCuota: date, fechaUltimaCuota: date, efectivoEntregado: money, esPagoUnico: bool, cuotas: [{ numero: int, fechaVencimiento: date, monto: money, montoCapital: money, montoInteres: money }] }`

### 5.2 Modelos de lectura

`PrestamoResumen` = `{ id, codigo: string ("P-000123"), clienteId, clienteNombre, capital, total, saldoPendiente, modalidad, estado: EstadoPrestamo, fechaEntrega: date, proximoVencimiento: date?, cuotasPagadas: int, totalCuotas: int, estaAtrasado: bool, diasAtraso: int, montoVencido: money }`

`PrestamoDetalle`:

```
id, codigo, version: string, estado: EstadoPrestamo, creadoEn: datetime
cliente: { id, nombreCompleto, dni?, telefono }
capital, tipoInteres, tasaInteres?, interesTotal, total
modalidad, reglaMensual?, diaPagoMensual?, formaPagoCapital: FormaPagoCapital, numeroCuotas (originales), totalCuotas (= mayor número de cuota no anulada)
montoCuotaManual?, pasoRedondeo, fechaEntrega, fechaPrimeraCuota, efectivoEntregado, notas?
numeroProrrogas: int, esPagoUnico: bool (FechaLibre, o Mensual con numeroCuotas = 1; admiten prórroga, igual que AlFinal cuando solo queda la última cuota), prestamoOrigenId?, prestamoRenovacionId?
saldoPendiente, capitalPendiente, interesPendiente, totalPagado, interesCobrado, interesCondonado: money
   (totalPagado e interesCobrado: suman pagos no anulados, incluida la liquidación)
proximoVencimiento: date?, cuotasPagadas: int, estaAtrasado: bool, diasAtraso: int, montoVencido: money
montoSugerido: money   (saldo de la cuota pendiente más antigua; 0 si no hay)
acciones: { puedeRegistrarPago, puedeProrrogar, puedeRenovar, puedeAnular, puedeLiquidar: bool }
cuotas: Cuota[]        (por numero)
pagos: Pago[]          (más reciente primero, incluye anulados)
eventos: Evento[]      (más reciente primero)
contrato: Contrato?    (§9)
```

`Cuota` = `{ id, numero: int, fechaVencimiento: date, fechaVencimientoOriginal: date, monto, montoCapital, montoInteres, pagadoCapital, pagadoInteres, interesCondonado, saldo: money, estado: EstadoCuota, fechaPagoCompleto: date?, vencida: bool, diasAtraso: int }` — `saldo` es 0 en `Prorrogada` y `Anulada`.

`Pago` = `{ id, fechaPago: date, monto, medio: MedioPago, tipo: TipoPago, nota?: string, anulado: bool, motivoAnulacion?: string, anuladoEn?: datetime, creadoEn: datetime, puedeAnular: bool, interesCondonado: money, aplicaciones: [{ cuotaId, numeroCuota: int, montoInteres, montoCapital, interesCondonado: money }] }`

`Evento` = `{ id, tipo: TipoEvento, fecha: datetime, descripcion: string }`

"Hoy", `vencida` y `diasAtraso` se calculan con la zona horaria del tenant (RN-07).

### 5.3 Rutas

| Método y ruta | Cuerpo / query | Respuesta |
|---|---|---|
| `POST /prestamos/vista-previa` | `CondicionesPrestamo` | `200 CronogramaPreview`. No guarda nada |
| `POST /prestamos` | `CondicionesPrestamo` + `{ clienteId: uuid }` | `201 PrestamoDetalle` |
| `GET /prestamos` | `?estado=<EstadoPrestamo>` (repetible) `&clienteId=&modalidad=&atrasado=true\|false&codigo=&page=&pageSize=` | `200 Paginado<PrestamoResumen>` por `fechaEntrega` desc |
| `GET /prestamos/{id}` | | `200 PrestamoDetalle` |
| `POST /prestamos/{id}/anular` | `{ motivo: string(3–250), version }` | `200 PrestamoDetalle`. Sin pagos válidos (`422 prestamo_con_pagos`); sus cuotas pasan a `Anulada`. Si es una renovación, revierte además la liquidación y reactiva el préstamo anterior |

## 6. Pagos (HU-04, HU-05)

Para pagar desde el tablero, el frontend primero lee `GET /prestamos/{id}` (obtiene `version` y `montoSugerido`).

**`POST /prestamos/{id}/pagos/vista-previa`** `{ monto: money (>0) }` → `200`:

```
{ monto, saldoAntes, saldoDespues: money, cancelaPrestamo: bool,
  aplicaciones: [{ cuotaId, numero: int, fechaVencimiento: date, saldoAntes: money,
                   montoInteres, montoCapital, saldoDespues: money, estadoResultante: EstadoCuota }] }
```

**`POST /prestamos/{id}/pagos`**

```
{ idempotencyKey: uuid, version: string, monto: money (>0), fechaPago: date,
  medio: MedioPago (no LiquidacionRenovacion), nota?: string(≤500) }
```
`fechaPago` entre `fechaEntrega` y hoy (el frontend propone hoy). Solo préstamos `Activo`/`Prorrogado`. → `201 { pago: Pago, prestamo: PrestamoDetalle }` (`200` si es reintento).

**`POST /prestamos/{id}/pagos/{pagoId}/anular`** `{ motivo: string(3–250), version }` → `200 PrestamoDetalle`. Revierte aplicaciones (RN-06). Anular un `SoloInteres` deshace la prórroga (la cuota nueva queda `Anulada`).

## 7. Prórroga y renovación (HU-06, HU-07)

**`POST /prestamos/{id}/prorroga/vista-previa`** `{ nuevaFechaVencimiento?: date }` → `200`:

```
{ monto: money (interés pendiente a cobrar; puede ser 0),
  cuotaActual: { cuotaId, numero, fechaVencimiento },
  nuevaCuota: { numero, fechaVencimiento, monto, montoCapital, montoInteres },
  fechaEditable: bool }
```

**`POST /prestamos/{id}/prorroga`**

```
{ idempotencyKey, version, fechaPago: date, medio: MedioPago, nota?: string,
  nuevaFechaVencimiento?: date (solo FechaLibre; > vencimiento actual) }
```
→ `201 { pago: Pago, prestamo: PrestamoDetalle }`. Si el interés pendiente es 0 (sin interés o ya pagado) se registra igualmente un `Pago` `SoloInteres` de `0.00` con medio `Otro`. La cuota nueva lleva el interés completo de la prorrogada.

**Pago total anticipado (RN-15, solo `AlFinal`)**

**`POST /prestamos/{id}/liquidacion/vista-previa`** `{ fechaPago?: date (defecto hoy), calculoInteres?: CalculoInteres (defecto MesCompleto) }` → `200`:

```
{ saldoVencido, interesMes, capital, interesAdelantado, monto, interesPerdonado: money,
  periodoDesde?, periodoHasta?: date, diasTranscurridos, diasPeriodo: int }
```

`monto` = `saldoVencido` + `interesMes` + `capital` − `interesAdelantado`.

**`POST /prestamos/{id}/liquidacion`** `{ idempotencyKey, version, fechaPago: date, medio: MedioPago, nota?: string(≤500), calculoInteres?: CalculoInteres }` → `201 { pago: Pago, prestamo: PrestamoDetalle }` (`200` si es reintento). Pago de tipo `LiquidacionAnticipada` (si el monto es 0, medio `Otro`); préstamo `Cancelado`. En las aplicaciones `montoInteres` puede ser negativo (interés adelantado que pasa a capital). Se anula con `/pagos/{pagoId}/anular`; antes de anularlo no se pueden anular los pagos anteriores (`422 pago_no_anulable`).

**`POST /prestamos/{id}/renovacion/vista-previa`** `{ nuevo: CondicionesPrestamo }` → `200 { saldoADescontar: money, efectivoEntregado: money, cronograma: CronogramaPreview }`. `422 renovacion_efectivo_insuficiente`.

**`POST /prestamos/{id}/renovacion`** `{ idempotencyKey, version, nuevo: CondicionesPrestamo }` → `201 { prestamoAnterior: PrestamoDetalle, prestamoNuevo: PrestamoDetalle }`. La liquidación lleva `fechaPago` = `nuevo.fechaEntrega`. El cliente es el del préstamo anterior (debe estar activo). Las cuotas pendientes del anterior quedan `Pagada`.

## 8. Corrección de fecha y WhatsApp (HU-12, HU-09)

**`PUT /prestamos/{id}/cuotas/{cuotaId}/fecha`** `{ nuevaFecha: date (≥ fechaEntrega y distinta de la actual), motivo: string(3–250), version }` → `200 PrestamoDetalle`. Solo cuotas `Pendiente`/`Parcial` de préstamos vigentes (`422 cuota_no_corregible`).

**`POST /prestamos/{id}/cuotas/{cuotaId}/recordatorio`** (sin cuerpo) → `200 { tipo: TipoMensaje, mensaje: string, telefono: string, url: string }` y registra el evento `RecordatorioAbierto`. `url` = `https://wa.me/<telefono>?text=<mensaje codificado>`. `tipo` según la fecha: pasada → `Vencido`, hoy → `VenceHoy`, futura → `ProximoAVencer`. `422 cuota_sin_saldo`. Nota para el frontend: para evitar el bloqueo de ventanas emergentes, abrir la pestaña en el gesto del usuario y asignarle la `url` al responder.

## 9. Contratos (HU-10, RN-11)

`PlantillaContrato` = `{ version: int, contenido: string, actualizadaEn: datetime, marcadores: [{ marcador: string, descripcion: string }] }`

Markdown restringido: `#`, `##`, `###`, párrafos, `**negrita**`, `*cursiva*`, listas `-` y `1.`, `---`, `\*` (asterisco literal), y los marcadores de RN-11 (`{{Cronograma}}` solo en una línea propia y como máximo 3 veces). Los saltos de línea dentro de un párrafo se respetan y cada dos líneas vacías de más dejan un renglón en blanco. Sin HTML, enlaces ni imágenes. Marcador desconocido → `400 validacion`. `contenido` ≤ 20 000 caracteres.

| Método y ruta | Cuerpo | Respuesta |
|---|---|---|
| `GET /plantilla-contrato` | | `200 PlantillaContrato` (versión activa; el tenant nace con una) |
| `PUT /plantilla-contrato` | `{ contenido }` | `200 PlantillaContrato` (nueva versión) |
| `GET /plantilla-contrato/versiones` | | `200 [{ version, creadaEn: datetime, activa: bool }]` |
| `POST /plantilla-contrato/restaurar` | | `200 PlantillaContrato` (nueva versión con el texto por defecto) |
| `POST /plantilla-contrato/vista-previa` | `{ contenido }` | `200 application/pdf` con datos de ejemplo |

`Contrato` = `{ tienePdfGenerado: bool, plantillaVersionUsada: int?, generadoEn: datetime?, tieneArchivoFirmado: bool, archivoFirmadoTipo: string? (MIME), adjuntadoEn: datetime? }`

| Método y ruta | Cuerpo | Respuesta |
|---|---|---|
| `POST /prestamos/{id}/contrato/generar` | | `200 Contrato`. Guarda una copia; volver a llamar la reemplaza de forma explícita. `422 prestamo_anulado` |
| `GET /prestamos/{id}/contrato/pdf` | | `200 application/pdf` (attachment) o `404` |
| `POST /prestamos/{id}/contrato/firmado` | `multipart/form-data`, campo `archivo` (≤10 MB; PDF, JPG, PNG, WEBP) | `200 Contrato`. `413`, `415` |
| `GET /prestamos/{id}/contrato/firmado` | | `200` binario con su `Content-Type` o `404` |

Las descargas exigen el access token: el frontend las pide como `blob`. Nunca hay URLs públicas.

## 10. Tablero y API de resumen (HU-01, HU-13)

`Totales` = `{ porCobrarHoy, totalVencido, cobradoHoy, capitalEnLaCalle: money }`
- `porCobrarHoy`: saldo de cuotas que vencen hoy. `totalVencido`: saldo de cuotas vencidas. `cobradoHoy`: pagos no anulados con `fechaPago` = hoy, sin liquidaciones. `capitalEnLaCalle`: capital pendiente de préstamos vigentes.

`ItemCobro` = `{ prestamoId, prestamoCodigo, cuotaId, numeroCuota: int, totalCuotas: int, clienteId, clienteNombre, fechaVencimiento: date, monto, saldo: money, diasAtraso: int, estadoCuota: EstadoCuota }`

**`GET /tablero`** → `200 { fecha: date, totales: Totales, vencidos: ItemCobro[], hoy: ItemCobro[], proximos: ItemCobro[] }`. Una fila por cuota con saldo > 0 de préstamos vigentes. `vencidos`: más días de atraso primero; `hoy`: por nombre; `proximos`: hoy+1 … hoy+7, por fecha y nombre.

### Tokens de API (solo con sesión de usuario)

`TokenApi` = `{ id, nombre: string, prefijo: string, creadoEn: datetime, ultimoUsoEn: datetime?, revocadoEn: datetime? }`

| Método y ruta | Cuerpo | Respuesta |
|---|---|---|
| `GET /tokens-api` | | `200 TokenApi[]` |
| `POST /tokens-api` | `{ nombre: string(1–100) }` | `201 TokenApi` + `{ token: string }` (`pst_…`, **se muestra una sola vez**; se guarda solo su hash) |
| `DELETE /tokens-api/{id}` | | `204` (revoca) |

**`GET /resumen-diario?dias=3`** — `Authorization: Bearer pst_…` (no acepta el JWT, y el token `pst_` no sirve para ningún otro endpoint). `dias` 0–30, defecto 3. Rate limit 30/minuto. `401 no_autenticado` si el token es inválido o está revocado.

```
{ fecha: date, zonaHoraria: string, totales: Totales,
  vencidas: ItemCobro[], hoy: ItemCobro[], proximas: ItemCobro[]  (hoy+1 … hoy+dias),
  prestamosActivos: [{ prestamoId, codigo, clienteId, clienteNombre, proximoVencimiento: date?,
                       saldoPendiente, montoVencido: money, estaAtrasado: bool, diasAtraso: int }] }  (por proximoVencimiento asc)
```

### Recuperación de contraseña (sin sesión; no existen si `Auth:PasswordEnabled=false`)

`GET /auth/acceso` incluye `recuperacion: bool` (hay correo y dirección pública configurados).

| Método y ruta | Cuerpo | Respuesta |
|---|---|---|
| `POST /auth/recuperar` | `{ email }` | `204` siempre, exista o no la cuenta |
| `POST /auth/restablecer` | `{ token, password }` | `204`; `409 enlace_invalido` si venció, ya se usó o no es válido; `400 validacion` si la contraseña no cumple |

El enlace del correo es `{App:UrlPublica}/restablecer#{token}`. Cambiar la contraseña revoca las sesiones y los tokens de API. Mismo límite de peticiones que el resto de `/auth`.
### Confirmación del correo

Se exige a las cuentas nuevas con contraseña cuando el ambiente puede enviar correos (`Auth:VerificarCorreo`, por defecto `true`).

| Método y ruta | Cuerpo | Respuesta |
|---|---|---|
| `POST /auth/registro` | como antes | `201` con sesión, o `202 { verificacionPendiente: true }` sin sesión |
| `POST /auth/verificar` | `{ token }` | `204`; `409 enlace_invalido` |
| `POST /auth/login` | como antes | `403 correo_sin_verificar` si la contraseña es correcta y falta confirmar (reenvía el enlace) |
### Términos y datos de la cuenta

- `POST /auth/registro` exige `aceptaTerminos: true`; `POST /auth/google` también, solo al crear el negocio.
- `GET /cuenta/exportar` → JSON con los datos del negocio en curso.
- `POST /cuenta/eliminar` `{ confirmacion: nombreNegocio }` → `204`; `409 confirmacion_incorrecta`. Borra datos, archivos y usuarios del negocio.
### Planes y panel del dueño

- `GET /plan` → `{ plan: "Gratis"|"Pago", hasta: date?, limites, uso }`.
- Crear préstamo, generar el primer contrato de un préstamo y exportar responden `409 plan_limite` al llegar al tope del plan gratuito. Pagos y consultas nunca se limitan.
- Solo el dueño (`Owner:Email` verificado; para el resto `404`): `GET /dueno/panel`, `PUT /dueno/cuentas/{id}/plan` `{ plan, hasta? }`, `PUT /dueno/limites` `{ prestamosActivos, contratos, exportacionesMes, diasResumen, cobradores, clientes }` (0–999999). El tope de clientes cuenta los activos y se aplica al crear o reactivar.
- La sesión incluye `usuario.esDueno`.
### Reportes, resumen por correo y cobradores

- `GET /reportes/anual?anio=` → `{ anio, anios, meses: [{ anio, mes, prestado, cobrado, interesCobrado }] }` (sin `anio`, el actual). `POST /reportes/excel?anio=` → `.xlsx` de ese año (cuenta como exportación).
- `GET /planes` → `{ precios: { precioMensual, precioAnual, yape, whatsapp }, limites }`. Solo el dueño: `PUT /dueno/precios` y `PUT /dueno/qr` `{ imagen: base64 | null }` (PNG o JPG, 500 KB). `GET /planes` incluye `qr` como `data:` o null.
- Al activar un plan de pago y 3 días antes de que venza se envía un correo al propietario del negocio.
- `GET /resumen-correo` → `{ activo, disponible, diasRestantes }`; `PUT /resumen-correo` `{ activo }`. Se envía desde las 7:00 de la zona del negocio a los propietarios con correo verificado, si hay vencidas o cobros del día.
- `GET|POST /cobradores` `{ nombre, correo }`, `PUT /cobradores/{id}` `{ activo }`, `GET|PUT /clientes/{id}/cobrador` `{ cobradorId }`. Crear exige correo configurado: el cobrador pone su contraseña con el enlace.
- Rol `Cobrador`: solo ve sus clientes; puede consultar, registrar pagos y abrir recordatorios. Lo demás responde `403`.
