# Reporte de QA

Fecha: 21/12/2026. Rama `feature/mvp`.

## 1. Resultados

| Nivel | Proyecto | Pruebas | Pasadas | Falladas |
|---|---|---|---|---|
| Unitarias de dominio | `tests/Prestamos.Domain.Tests` | 87 | 87 | 0 |
| Unitarias de aplicación | `tests/Prestamos.Application.Tests` | 50 | 50 | 0 |
| Integración (SQL Server y Azurite reales, Testcontainers) | `tests/Prestamos.Api.IntegrationTests` | 65 | 65 | 0 |
| E2E Playwright, por viewport | `tests/e2e/specs` | 37 | 37 | 0 |

E2E por viewport: 360x800 37/37, 390x844 37/37, 768x1024 37/37, 1366x768 37/37, 1920x1080 37/37 (185/185), sin reintentos, ejecutado tras `npm ci` limpio y con los servicios reconstruidos. Dos viewports en paralelo (2 workers cada uno): unos 11 minutos en total.

`dotnet build Prestamos.slnx`: 0 advertencias, 0 errores.

Cobertura de `Prestamos.Domain` (coverlet, solo sus pruebas unitarias): **93.35 % de líneas** (955/1023) y **91.2 % de ramas** (374/410). Meta: 90 %.

Las revisiones de `tests/e2e/responsive` no forman parte de estas cifras. La comprobación PWA (`pwa.spec.ts`, 390x844) pasa; `revision-ux.spec.ts` es de la revisión UX (`docs/revision-ux.md`) y no se repitió.

## 2. Casos de referencia (especificación, sección 7)

| Casos | Dominio | E2E |
|---|---|---|
| 1, 2, 3, 4, 5, 6, 14 (cronograma y redondeo) | `CasosReferenciaTests` | `prestamos.spec.ts` |
| 7, 8, 9 (pagos) | `CasosReferenciaTests` | `pagos.spec.ts` |
| 10, 11 (prórroga) | `CasosReferenciaTests` | `prorroga.spec.ts` |
| 12, 13 (renovación) | `CasosReferenciaTests` | `renovacion.spec.ts` |
| 15 (aislamiento) | `AislamientoTests`, `TenantIsolationTests` (integración) | `aislamiento.spec.ts` |

Historias: HU-01 `tablero`, HU-02/08/14 `clientes`, HU-03 `prestamos`, HU-04/05 `pagos`, HU-06 `prorroga`, HU-07 `renovacion`, HU-09/12 `cuotas` (y `tablero`), HU-10 `contrato`, HU-11/13 `configuracion`.

## 3. Cómo ejecutar el E2E

Con el stack levantado y un límite de registro alto (cada prueba registra un tenant nuevo):

```bash
AUTH_RATE_LIMIT=2000 docker compose -p prestamos up -d
cd tests/e2e
npm ci
npm run browsers   # Chromium dentro de node_modules, nada global
E2E_VIEWPORT=360x800 npx playwright test
```

Las configuraciones fijan `PLAYWRIGHT_BROWSERS_PATH=0`. Después de cada `npm ci` hay que repetir `npm run browsers`.

`AUTH_RATE_LIMIT` solo afecta al compose de desarrollo (por defecto 60). El valor por defecto de la API sigue siendo 10 por minuto y está probado (`LimitesTests`, `AuthTests`).

## 4. Fallos encontrados y corregidos

### B-01 (alto): los contratos no funcionaban en el stack de docker compose

- Causa: la clave de la cuenta de Azurite en `docker-compose.yml` no era la del emulador y no era una cadena de conexión válida.
- Efecto: generar, adjuntar y descargar contratos respondía `500`. También `GET /prestamos/{id}/contrato/pdf` de otro tenant respondía `500` en lugar de `404`.
- Reproducir (antes del cambio): levantar el stack, abrir un préstamo y pulsar "Generar PDF".
- Corrección: clave pública del emulador. Prueba: `ComposeTests` usa la cadena del compose contra Azurite real (falla con la clave anterior).

### Ajustes en las pruebas (no eran fallos del producto)

- E2E: esperas añadidas antes de leer la vista previa, una prueba sin sesión y `fechaPago` obligatoria en el ayudante de la API.
- E2E: tiempos de espera a 120 s por prueba y 20 s por aserción, 2 workers. Con la máquina al 90-99 % de CPU había expiraciones que no se repetían al ejecutar a solas.
- Playwright: las configuraciones no fijaban dónde buscar el navegador y, sin la variable de entorno, pedían uno no descargado. Ahora la fijan y la versión queda anclada en 1.66.1.
- Rendimiento del tablero: se midió 2.1 a 2.7 s cuando corría en paralelo con otras colecciones y sus contenedores. Ahora corre sola (`DisableParallelization`), con el mismo umbral de 1.5 s.

## 5. Pruebas añadidas

- `ValidadoresTests`: validación de entradas de todos los casos de uso con escritura.
- `LimitesTests`: límite de registro (con `Retry-After`) y del resumen diario.
- `AuditoriaTests`: RN-14 con usuario, fecha UTC y sin DNI ni teléfono.
- `ComposeTests`: cadena de almacenamiento del compose.
- E2E: pagos, prórroga, renovación, corrección de fecha, WhatsApp, contrato, configuración, plantillas, token de API y aislamiento.

## 6. Abiertos y riesgos

No quedan fallos abiertos conocidos en backend ni en frontend a partir de estas pruebas.

| Id | Severidad | Observación |
|---|---|---|
| O-01 | Baja | Una cadena de almacenamiento inválida solo se detecta al usar un contrato (500); `/health/ready` no comprueba el almacenamiento. |
| O-02 | Baja | Rendimiento del tablero con 1,000 préstamos: 0.5 a 1.1 s sin competir por CPU en esta máquina (límite 1.5 s), sin contar la red 4G. Conviene volver a medir en Azure. |

No verificado: instalación de la PWA en un dispositivo real, apertura real de WhatsApp (se intercepta `wa.me`) y ejecución del E2E en CI.
