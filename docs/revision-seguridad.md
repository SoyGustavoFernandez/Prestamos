# Revisión de seguridad

**Fecha:** 21/12/2026. **Alcance:** código, configuración, historial git y stack local (`docker compose -p prestamos`), con pruebas no destructivas y datos ficticios.

**Resultado:** 1 alto y 4 medios, todos corregidos y verificados. Sin hallazgos altos o medios abiertos.

## Hallazgos altos y medios

| ID | Hallazgo | Severidad | Evidencia | Corrección | Estado y verificación |
|---|---|---|---|---|---|
| S-01 | `tar` vulnerable en las herramientas de desarrollo del frontend (no se publica en la imagen web) | Alta | `npm audit`: `tar` 7.5.24, vía `@angular/cli` | `overrides` en `web/prestamos-web/package.json` (`tar` ^8.1.12) | Cerrado. `npm audit`: 0 vulnerabilidades |
| S-02 | El bloqueo tras 5 fallos se evadía con intentos en paralelo (los contadores se perdían por conflicto de concurrencia) | Media | 25 fallos simultáneos y después la contraseña correcta respondía `200` | Los intentos sobre una cuenta se serializan con `sp_getapplock` dentro de una transacción y se relee el usuario (`ServicioAutenticacion`). Una cuenta bloqueada tarda lo mismo que una inexistente | Cerrado. Prueba `Los_intentos_en_paralelo_tambien_bloquean_la_cuenta`; en el stack responde `401` |
| S-03 | Fuera de desarrollo la API arrancaba con la clave JWT publicada, la semilla con contraseña conocida o la cookie sin `Secure` | Media | Solo se validaba la longitud de `Jwt:Key` | `ConfiguracionSegura`: fuera de `Development` y `Testing` no arranca con clave, contraseña SQL o almacenamiento de desarrollo, semilla activa ni cookie insegura | Cerrado. Prueba `En_produccion_no_arranca_con_valores_de_desarrollo` (5 casos) |
| S-04 | Una plantilla de contrato con cientos de `{{Cronograma}}` (hasta 730 filas cada uno) podía agotar la memoria de la API; el registro es público | Media | Revisión de código (20 000 caracteres admiten más de 1 000 tablas). No se ejecutó, para no hacer una prueba de denegación de servicio | Máximo 3 apariciones (validador y dominio); contrato de API actualizado | Cerrado. Prueba `La_plantilla_de_contrato_limita_las_repeticiones_del_cronograma` |
| S-05 | Dependencias de desarrollo del frontend con avisos moderados (`typescript-eslint`, `semver`, `minimatch`, `css-what`, `glob`) | Media | `npm audit`: 24 moderadas; con `--omit=dev`, 0 | `typescript-eslint` 8.77.0 y `overrides` | Cerrado. `npm audit`: 0; lint, build y pruebas en verde |

## Hallazgos bajos corregidos

| ID | Hallazgo | Corrección y verificación |
|---|---|---|
| S-06 | `500` con tipo de plantilla numérico, `page` enorme, `tasasDisponibles: null`, importes manuales gigantes o un formulario `multipart` mal formado | Responden `400 validacion`. Pruebas en `SeguridadTests`; sondas en el stack |
| S-07 | Cualquier petición, también anónima, admitía 11 MB de cuerpo | 1 MB en general; 11 MB solo al subir el contrato firmado. En el stack: JSON de 2 MB `413`; archivo de 9.9 MB `200` y de 10.5 MB `413` |
| S-08 | La app web no enviaba HSTS | Cabecera en `web/nginx.conf`, verificada en el stack |

## Hallazgos bajos aceptados

| ID | Hallazgo | Justificación y pendiente |
|---|---|---|
| S-09 | El registro revela si un correo existe (`409 email_en_uso`) | Lo exige el contrato y evitarlo requiere verificar el correo (fuera del MVP). Limitado por IP |
| S-10 | Sin límite de peticiones en `refresh`, `logout` ni en los endpoints autenticados (generar PDF incluido) | Cerrado el 01/01/2027: 120 por minuto por IP en `refresh` y `logout`; 600 por negocio con sesión y 20 al generar archivos. Pruebas en `LimitesTests` |
| S-11 | El bloqueo por cuenta permite a un tercero bloquear a un usuario 15 minutos | Contrapartida conocida del bloqueo; limitado por IP |
| S-12 | El access token sigue valiendo hasta 15 minutos tras cerrar sesión o suspender el tenant | Vida corta y solo en memoria (ADR 0003) |
| S-13 | Los tokens de API no caducan | Solo lectura, sin DNI ni teléfono, revocables y guardados como hash |
| S-14 | La CSP de la web admite estilos en línea | Lo necesita Angular Material; los scripts siguen restringidos a `'self'` |
| S-15 | El teléfono va en la URL `https://wa.me/…` | Es el mecanismo de RN-12. Solo viaja en la respuesta y no se registra en logs |
| S-16 | Credenciales de desarrollo en el repositorio y su historial (SQL, JWT, Azurite, usuarios demo) | Ficticias y públicas; S-03 impide usarlas fuera de desarrollo. No se hallaron secretos reales |
| S-17 | Imágenes Docker y acciones de CI fijadas por etiqueta, no por digest | Fijarlas al preparar el despliegue |

## Antes de desplegar

- `ASPNETCORE_ENVIRONMENT=Production` (con `Development` no se aplican las comprobaciones de S-03).
- Configurar `ForwardedHeaders:Enabled` y `KnownNetworks` con el proxy real: sin ello todos los clientes comparten el límite de peticiones; con redes demasiado amplias, la IP se puede falsificar.
- TLS y redirección a HTTPS en el proxy o con `Https:Redirect=true`; restringir `AllowedHosts`.
- `Jwt:Key` en Key Vault y Blob Storage con Managed Identity (ADR 0003 y 0005).

## Revisado sin hallazgos

- **Aislamiento (RN-01):** filtro global en todas las entidades de tenant; `IgnoreQueryFilters` solo en la búsqueda del token por hash; el único SQL sobre datos de tenant está parametrizado y acotado; `clienteId`, `pagoId` y `cuotaId` ajenos dan `404`.
- **Sesión:** JWT con emisor, audiencia, algoritmo y vigencia validados; refresco en cookie `HttpOnly`, `SameSite=Strict`, rotativo, con revocación de la familia al reutilizarlo.
- **Token de API:** solo sirve para `resumen-diario`, que a su vez no acepta el JWT.
- **Archivos:** tipo por *magic bytes*, nombre aleatorio, contenedor privado, descarga autorizada como adjunto y con `nosniff`.
- **Inyección y XSS:** sin HTML en el PDF, marcadores de una sola pasada, mensaje de WhatsApp codificado, sin `innerHTML` ni `bypassSecurityTrust` en Angular.
- **Otros:** sin CORS (mismo origen), OpenAPI solo en desarrollo, contenedores sin root, sin DNI ni teléfono en los logs tras la prueba.
- **NuGet:** `dotnet list package --vulnerable --include-transitive` sin resultados.

## Nota sobre las dependencias

`tar` 8 declara Node 22 o superior. Con Node 20 (local y CI) `npm` solo avisa; `tar` lo usa la CLI de Angular para instalar paquetes, no para compilar. `ng add` y `ng update` no se probaron: si fallan, ejecutarlos con Node 22 o superior.
