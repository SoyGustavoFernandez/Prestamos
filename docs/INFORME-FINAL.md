# Informe final: MVP del Sistema de Control de Préstamos

Fecha: 22/12/2026 · Rama: `feature/mvp`

## Qué se construyó

- API .NET 10 (Clean Architecture, CQRS con mediador propio) sobre SQL Server, con aislamiento por tenant.
- Aplicación Angular 21, mobile-first e instalable (PWA).
- HU-01 a HU-14: tablero, clientes, préstamos con vista previa, pagos y anulación, prórroga, renovación, contratos en PDF, recordatorios por WhatsApp, configuración, API de resumen y búsqueda.
- Docker Compose (web, API, SQL Server, Azurite), CI en GitHub Actions y documentación.

## Cómo ejecutarlo

```powershell
docker compose up -d --build --wait
```

Web en http://localhost:4280 y API en http://localhost:5180. Más detalle en [README.md](../README.md) y [guía de uso](guia-de-uso.md).

**No use `docker compose down -v`:** borra la base de datos y los archivos.

### Credenciales de desarrollo (ficticias, solo locales)

| Negocio | Correo | Contraseña |
|---|---|---|
| Créditos Demo Norte | `demo.norte@prestamos.test` | `Dev-Only-Demo-2026` |
| Préstamos Demo Sur | `demo.sur@prestamos.test` | `Dev-Only-Demo-2026` |

## Resultados de pruebas (verificación final sobre una copia levantada desde cero)

| Comprobación | Resultado |
|---|---|
| `dotnet build` | 0 advertencias, 0 errores |
| `dotnet test` | 213/213 (dominio 87, aplicación 50, integración 76) |
| Lint y build web | sin errores |
| Pruebas unitarias web | 15/15 |
| E2E en 360x800, 390x844, 768x1024, 1366x768 y 1920x1080 | 185/185 |
| Responsive y accesibilidad, 320 a 1920 px | 30 pantallas por ancho, 0 hallazgos; PWA en verde |
| Cobertura del dominio (medida en la fase de QA) | 93.35 % líneas, 91.2 % ramas |
| Tablero con 1 000 préstamos activos (local) | entre 0.2 y 0.65 s (límite 1.5 s) |

## Capturas destacadas

- [Tablero en celular](capturas/390x844/05-tablero.png)
- [Vista previa del cronograma](capturas/390x844/14-prestamo-nuevo-vista-previa.png)
- [Vista previa de un pago](capturas/390x844/18-pagar-vista-previa.png)
- [Detalle de préstamo en escritorio](capturas/1366x768/15-prestamo-detalle-diario.png)

## Decisiones importantes

El registro completo está en [decisiones.md](decisiones.md).

- "Pago único" es fecha libre, o mensual de una sola cuota.
- Una liquidación por renovación solo se revierte anulando el préstamo nuevo.
- Mediador propio y FluentAssertions 7, para evitar licencias comerciales.
- Angular 21, porque Angular 22 exige un Node más nuevo que el instalado.

## Seguridad

1 hallazgo alto y 4 medios, corregidos; ninguno alto ni medio abierto. Los riesgos bajos aceptados están en [revision-seguridad.md](revision-seguridad.md).

## Deuda técnica y no verificado

- Sin probar en dispositivos reales, Safari, Firefox, lector de pantalla ni zoom al 200 %.
- La instalación real de la PWA y el envío real por WhatsApp no se probaron.
- El tablero se alarga mucho con muchos cobros (falta paginar o agrupar).
- `/health/ready` no comprueba el almacenamiento de archivos.
- Blob Storage con Managed Identity no está implementado (se usa cadena de conexión).
- QuestPDF usa licencia Community: confirmar que se cumplen sus condiciones.
- La base local conserva negocios creados por las pruebas automáticas; no son visibles desde otras cuentas.

## Ambiente de pruebas en Azure

Se trabaja en una sesión aparte, en la rama `claude/recursing-archimedes-6da1db`, **sin fusionar** con `feature/mvp`. Según su último reporte, no comprobado desde aquí:

- La aplicación respondió en https://ca-prestamos.blacksmoke-360c2559.brazilsouth.azurecontainerapps.io
- El registro es público: cualquiera con la URL puede crear una cuenta.
- Hay un registro de contenedores provisional (`acrprestamosuatgfs`) de unos 5 USD al mes.
- El despliegue continuo aún no funciona: faltan el repositorio privado en GitHub, el secreto `GHCR_TOKEN` y el push a `uat`. Los pasos están en `docs/despliegue-uat.md` de esa rama.

## Siguientes pasos para la versión 2

1. **Cobradores:** rol, asignación de clientes o rutas y registro de quién cobró.
2. **WhatsApp automático:** API oficial de WhatsApp Business, con consentimiento del cliente y resumen diario al prestamista.
3. **Suscripciones:** planes, pasarela de pago y suspensión de tenants morosos.
4. Antes de producción: copias de seguridad probadas, Application Insights y Managed Identity.
