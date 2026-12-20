# Backlog del MVP

Fuentes: docs 01, 02 y 03. Los huecos resueltos están en `decisiones.md` (D-Fxx). Las tareas van en orden de ejecución; cada una termina compilando y con sus pruebas en verde.

## E0. Base

| ID | Tarea | Criterios de aceptación verificables |
|---|---|---|
| T01 | Solución .NET 10 (Clean Architecture), app Angular 21, proyectos de prueba | `dotnet build` y `ng build` sin errores; una prueba de arquitectura o revisión de referencias confirma que Domain no depende de nada y Application solo de Domain |
| T02 | docker-compose `prestamos`: web 4280, api 5180, SQL 14333, Azurite 10000-10002 | `docker compose up` levanta los 4 servicios y `/health` responde 200 |
| T03 | Base de API: `/api/v1`, ProblemDetails, OpenAPI (dev), Serilog con correlación, `TimeProvider`, cabeceras de seguridad, CORS | Errores devuelven ProblemDetails; los logs no contienen DNI ni teléfono |
| T04 | CI en GitHub Actions y ADRs | El workflow ejecuta build, pruebas y lint |

## E1. Dominio (TDD: primero las pruebas)

| ID | Tarea | Criterios |
|---|---|---|
| T10 | `Dinero`, `Dni`, `Telefono`, redondeo al paso | Solo `decimal`; D-F17 para teléfono |
| T11 | Generación de cronograma e interés (RN-02 a RN-05; D-F13, D-F14) | Casos 1-6 y 14 en verde; Σ montos = Total; Σ capital = Capital; capital e interés ≥ 0 |
| T12 | Aplicación de pagos y estados (RN-06, RN-07) | Casos 7-9 en verde; interés antes que capital; excedente al saldo rechazado; saldo 0 → Cancelado |
| T13 | Anulación de pago y de préstamo (D-F04, D-F06, D-F07) | Revierte aplicaciones y estados; el pago queda marcado, no borrado; préstamo con pagos válidos no se anula |
| T14 | Prórroga (RN-08; D-F01, D-F02, D-F08, D-F09) | Casos 10 y 11 en verde; rechazada si no es pago único o hay capital pagado |
| T15 | Renovación y su reversa (RN-09; D-F03, D-F05) | Casos 12 y 13 en verde; efectivo = capital nuevo − saldo > 0 |
| T16 | Corrección de fecha (D-F16) y derivados de atraso | Vencida = fecha < hoy ∧ saldo > 0, probado con reloj falso en el límite de medianoche de America/Lima |
| T17 | Cobertura | Domain ≥ 90% |

## E2. Plataforma y seguridad

| ID | Tarea | Criterios |
|---|---|---|
| T20 | EF Core, migraciones, índices (modelo §5), `rowversion`, filtro global de tenant y rechazo al guardar | Toda entidad salvo Tenant tiene `TenantId`; guardar una entidad de otro tenant falla; dinero `decimal(18,2)`; fechas `DateOnly` |
| T21 | Identity + JWT + refresh en cookie HttpOnly, registro self-service (D-F12), bloqueo y rate limiting de login | Registro crea tenant con valores por defecto; intentos repetidos bloquean/429 |
| T22 | Auditoría y `EventoPrestamo` | Cada acción de RN-14 genera registro con usuario y fecha UTC |
| T23 | Datos semilla: 2 tenants, ~20 clientes cada uno, todas las modalidades, parciales, adelantos, atrasos, prórrogas, una renovación | Fechas relativas a hoy (el tablero nunca queda vacío); datos ficticios; credenciales solo de desarrollo en README |

## E3. API (cada endpoint con prueba de integración sobre SQL Server real)

| ID | Tarea | Criterios |
|---|---|---|
| T30 | Configuración del tenant y plantillas de mensajes (HU-11) | Tasas, paso (0.01/0.10/0.50/1.00), zona IANA válida, datos del prestamista, 3 plantillas; auditado; no altera préstamos existentes |
| T31 | Clientes: CRUD, desactivar, búsqueda, detalle (HU-02, HU-08, HU-14) | DNI de 8 dígitos único por tenant (opcional); búsqueda por nombre, DNI o teléfono sin datos personales en URL de logs; no hay borrado |
| T32 | Préstamos: previsualizar, crear, detalle, anular (HU-03, HU-08) | La vista previa coincide con lo guardado; código `P-000123` correlativo; detalle con cronograma, pagos, eventos y contrato |
| T33 | Pagos: previsualizar aplicación, registrar, anular (HU-04, HU-05; D-F15) | Idempotencia; doble registro concurrente → un solo pago o 409; anular exige motivo |
| T34 | Prórroga y renovación (HU-06, HU-07) | Renovación en una sola transacción; vista previa muestra saldo descontado y efectivo |
| T35 | Corrección de fecha (HU-12) | Motivo obligatorio; auditoría con fecha anterior y nueva |
| T36 | Tablero (HU-01; D-F10, D-F11) | Vencidos por días de atraso desc, Hoy, Próximos 7; 4 totales; < 1.5 s con 1,000 préstamos activos (medido en prueba) |
| T37 | Recordatorio WhatsApp (HU-09; D-F18) | URL `wa.me/51XXXXXXXXX?text=` codificada; marcadores sustituidos; evento "recordatorio abierto" |
| T38 | Contratos: plantilla versionada, PDF con QuestPDF, adjunto firmado (HU-10; D-F19) | Todos los marcadores de RN-11; PDF guardado no cambia al editar la plantilla; adjunto pdf/jpg/png/webp validado por magic bytes, ≤ 10 MB, nombre aleatorio, descarga solo autorizada |
| T39 | Token y `GET /api/v1/resumen-diario` (HU-13; D-F20) | Token guardado como hash, revocable, solo lectura, rate limited; préstamos ordenados por próximo vencimiento |
| T40 | Aislamiento de tenant en todos los endpoints por ID | Caso 15: tenant A sobre recurso de B → 404 (lectura, escritura, archivos, token) |

## E4. Frontend (mobile-first)

| ID | Tarea | Criterios |
|---|---|---|
| T50 | Shell: registro, login, navegación (barra inferior < 1024 px; menú lateral ≥ 1024 px), formatos `S/ 1,234.56` y `dd/MM/yyyy`, estados carga/vacío/error | Rutas protegidas; semana desde lunes; errores ProblemDetails visibles en español |
| T51 | Tablero (HU-01) | Tarjetas en celular, tabla en escritorio; 4 totales; "Registrar pago" y "WhatsApp" por fila; estado con color y texto/ícono |
| T52 | Clientes y búsqueda (HU-02, HU-14, HU-08) | `inputmode` `tel`/`numeric`; validación DNI y teléfono |
| T53 | Nuevo préstamo con vista previa; detalle y anulación (HU-03, HU-08) | 4 modalidades y 3 tipos de interés; fecha libre sin valor por defecto; error de redondeo con sugerencia |
| T54 | Pago y anulación (HU-04, HU-05) | Monto sugerido = saldo de la cuota más antigua; aplicación visible antes de confirmar; `IdempotencyKey` por intento |
| T55 | Prórroga, renovación, corrección de fecha (HU-06, HU-07, HU-12) | Acciones solo cuando aplican; confirmación con montos |
| T56 | WhatsApp, contrato, configuración, plantillas, token API (HU-09 a HU-11, HU-13) | La ventana de WhatsApp no la bloquea el navegador; descarga/subida de contrato |
| T57 | PWA | Manifest, íconos, instalable; caché solo de la app (no de datos de la API) |

## E5. Calidad y cierre

| ID | Tarea | Criterios |
|---|---|---|
| T60 | E2E Playwright HU-01 a HU-10 (y humo de HU-11 a HU-14) | Verdes en 360×800, 390×844, 768×1024, 1366×768, 1920×1080 |
| T61 | Revisión responsive y accesibilidad | Sin scroll horizontal desde 320 px; objetivos ≥ 44 px; contraste AA; navegación por teclado; capturas en `docs/capturas/<viewport>/` |
| T62 | Revisión de seguridad (OWASP Top 10) | Sin hallazgos altos o medios abiertos |
| T63 | README, guía de uso, configuración preparada para Azure (Azure SQL, Blob privado, Key Vault, backups diarios cifrados documentados) | Sin secretos en el repositorio |

## Matriz de trazabilidad

| Requisito | Tareas | | Requisito | Tareas |
|---|---|---|---|---|
| RN-01 | T20, T40 | | HU-01 | T36, T51 |
| RN-02 | T11, T32, T53 | | HU-02 | T31, T52 |
| RN-03 | T11, T30, T53 | | HU-03 | T11, T32, T53 |
| RN-04 | T11, T53 | | HU-04 | T12, T33, T54 |
| RN-05 | T11 | | HU-05 | T13, T33, T54 |
| RN-06 | T12, T13, T33 | | HU-06 | T14, T34, T55 |
| RN-07 | T16, T36 | | HU-07 | T15, T34, T55 |
| RN-08 | T14, T34 | | HU-08 | T31, T32, T52, T53 |
| RN-09 | T15, T34 | | HU-09 | T37, T56 |
| RN-10 | T16, T35 | | HU-10 | T38, T56 |
| RN-11 | T38 | | HU-11 | T30, T56 |
| RN-12 | T37, T56 | | HU-12 | T35, T55 |
| RN-13 | T31, T52 | | HU-13 | T39, T56 |
| RN-14 | T22 | | HU-14 | T31, T52 |

| RNF | Tareas | | Caso §7 | Tareas / prueba |
|---|---|---|---|---|
| Responsive | T50, T51, T60, T61 | | 1-2 (redondeo diario) | T11 |
| PWA | T57 | | 3-5 (mensual) | T11 |
| Rendimiento | T36 | | 6 (manual) | T11 |
| Seguridad | T03, T21, T38, T62 | | 7-9 (pagos) | T12 |
| Datos personales | T03, T39, T63 | | 10-11 (prórroga) | T14 |
| Dinero | T10, T20 | | 12-13 (renovación) | T15 |
| Fechas | T16, T20 | | 14 (redondeo inválido) | T11 |
| Idioma | T50 | | 15 (aislamiento) | T40 |
| Disponibilidad | T63 | | | |
| Accesibilidad | T61 | | | |
