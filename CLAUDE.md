# Convenciones del proyecto

Sistema de control de préstamos: API .NET 10 (Clean Architecture + CQRS con mediador propio), Angular 21 PWA, SQL Server, Azure Blob / Azurite. Instalación y detalles en `README.md`. Trabajo de agentes: `docs/reglas-de-trabajo.md`.

## Fuente de verdad

- `docs/01-especificacion-funcional.md` (RN-xx, HU-xx), `docs/02-modelo-de-dominio.md`, `docs/03-arquitectura-y-stack.md`. No contradecir ninguna RN-xx.
- `docs/contrato-api.md`: actualizarlo junto con cualquier cambio de la API.
- Decisiones no especificadas: registrarlas en `docs/decisiones.md` (fecha, decisión, alternativas, motivo).

## Reglas de dependencia

- `Prestamos.Domain` no depende de nada.
- `Prestamos.Application` depende solo de `Domain`; define los puertos.
- `Prestamos.Infrastructure` depende de `Application` (EF Core, Identity, PDF, almacenamiento).
- `Prestamos.Api` referencia `Infrastructure` (y, a través de ella, el resto); solo endpoints, autenticación y middleware.
- Los cálculos de dinero viven en el dominio (agregado `Prestamo`), no en la API ni en la web.

## Código

- Código en inglés; se permiten nombres de dominio en español (`Prestamo`, `Cuota`, `Pago`). Documentos, textos de la interfaz y JSON de dominio en español.
- Dinero siempre `decimal`, redondeo explícito. "Hoy" se calcula con `TimeProvider` y la zona horaria del tenant.
- Toda entidad de negocio lleva `TenantId` y pasa por el filtro global; no usar `IgnoreQueryFilters` sobre datos de tenant.
- Sin DNI ni teléfono en logs ni en URLs de la API.
- `TreatWarningsAsErrors` activo. Versiones de NuGet en `Directory.Packages.props`.
- No usar librerías comerciales: MediatR >= 13 y FluentAssertions >= 8 quedan fuera (FluentAssertions fijado en 7.x).
- No quitar ni renombrar `data-testid` sin actualizar `tests/e2e` (`web/prestamos-web/TESTIDS.md`).
- Datos de prueba siempre ficticios. Ningún secreto real en el repositorio.

## Comandos

```bash
docker compose up -d --build --wait      # web 4280, api 5180, SQL 14333, Azurite 10000-10002
dotnet build Prestamos.slnx
dotnet test Prestamos.slnx               # necesita Docker
dotnet tool restore                      # dotnet-ef local
cd web/prestamos-web && npm ci && npm run lint && npm run build && npm test -- --watch=false
```

E2E y responsive: ver `README.md` (requieren `AUTH_RATE_LIMIT=2000`; la revisión responsive sobrescribe `docs/capturas/` salvo con `UX_SIN_CAPTURAS=1`).

Nueva migración:

```bash
dotnet ef migrations add <Nombre> --project src/Prestamos.Infrastructure --startup-project src/Prestamos.Infrastructure -o Persistence/Migrations
```

## Entorno

- No instalar software global ni cambiar la configuración del sistema.
- Proyecto de compose `prestamos`. No tocar contenedores, procesos, puertos ni volúmenes ajenos; no usar `down -v` sin que se pida.

## Git

- Commits Conventional Commits, en inglés, **una sola línea**, sin coautor ni líneas de atribución.
- Autor: `soygustavofernandez` (identidad git local del repositorio). **Nunca** la cuenta laboral; verificar con `git config user.name` y `git config user.email` antes de un commit.
- No hacer push, no publicar ni tocar Azure sin autorización expresa del usuario.
