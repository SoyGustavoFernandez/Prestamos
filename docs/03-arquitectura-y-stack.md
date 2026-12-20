# Sistema de Control de Préstamos — Arquitectura y stack

## 1. Stack

| Capa | Tecnología |
|---|---|
| Backend | .NET 10 (LTS), ASP.NET Core Web API |
| Arquitectura | Clean Architecture + CQRS (MediatR o mediador propio), DDD táctico en el dominio |
| Persistencia | Azure SQL Database en producción; SQL Server 2022 en contenedor Docker para desarrollo y pruebas. EF Core (proveedor SqlServer) con migraciones |
| Validación | FluentValidation |
| Autenticación | ASP.NET Core Identity + JWT (access token corto + refresh token en cookie HttpOnly) |
| PDF | QuestPDF (licencia Community mientras aplique) renderizando la plantilla Markdown restringida |
| Archivos | Abstracción `IAlmacenamientoArchivos`: Azurite (emulador de Azure Storage) o disco local en desarrollo; Azure Blob Storage (contenedor privado) en producción. Nunca URLs públicas. |
| Logs | Serilog (consola + archivo), correlación por request, sin datos personales en logs |
| Frontend | Angular (última versión estable), standalone components, signals, Angular Material o Tailwind CSS (decisión en ADR), PWA con `@angular/pwa` |
| Pruebas | xUnit + FluentAssertions, Testcontainers (SQL Server) para integración, Playwright para E2E |
| Contenedores | Docker + docker-compose para desarrollo (api, web, sqlserver, azurite) |
| Nube | Microsoft Azure |
| CI/CD | GitHub Actions: build, pruebas, lint; despliegue a Azure en una fase posterior |

## 2. Estructura de la solución

```
/src
  /Prestamos.Domain           entidades, value objects (Dinero, Telefono, Dni), reglas, eventos de dominio
  /Prestamos.Application      comandos, consultas, handlers, validadores, interfaces (puertos)
  /Prestamos.Infrastructure   EF Core, repositorios, Identity, QuestPDF, almacenamiento, reloj
  /Prestamos.Api              endpoints, autenticación, middleware, OpenAPI
/web
  /prestamos-web              Angular
/tests
  /Prestamos.Domain.Tests
  /Prestamos.Application.Tests
  /Prestamos.Api.IntegrationTests
  /e2e                        Playwright
/docs
docker-compose.yml
```

Reglas de dependencia: Domain no depende de nada; Application solo de Domain; Infrastructure y Api dependen hacia adentro.

## 3. Decisiones clave

1. **Multi-tenant con base de datos compartida y columna `TenantId`.** Filtro global de EF Core por `TenantId` tomado del usuario autenticado (`ITenantActual`). Al guardar, `TenantId` se asigna automáticamente y se rechaza cualquier entidad de otro tenant. Pruebas de integración dedicadas a intentar acceso cruzado.
2. **Dinero como value object `Dinero`** sobre `decimal`, con redondeo explícito; nunca `double`.
3. **Reloj inyectable** (`TimeProvider`) y "hoy" calculado con la zona horaria del tenant. Imprescindible para probar vencimientos.
4. **El dominio calcula; la base de datos guarda.** Cronograma, aplicación de pagos, prórroga y renovación viven en el agregado `Prestamo` y se prueban sin base de datos.
5. **Lecturas optimizadas** para el tablero (proyecciones directas con EF Core / SQL), separadas de los comandos.
6. **Concurrencia optimista** en `Prestamo` (columna `rowversion` de SQL Server) para evitar doble registro de pagos.
7. **Idempotencia** en registrar pago: el cliente envía un `IdempotencyKey`.
8. **API versionada** `/api/v1/...`, errores con `ProblemDetails`, OpenAPI disponible en desarrollo.
9. **Token de API por tenant** (hash guardado, solo lectura, revocable) para `GET /api/v1/resumen-diario`.

## 4. Frontend y diseño responsive

- **Mobile-first.** El usuario principal registrará pagos desde el celular en la calle.
- Breakpoints: < 600 px (celular), 600–1023 px (tablet), ≥ 1024 px (escritorio).
- Navegación: barra inferior en celular (Tablero, Clientes, Nuevo préstamo, Configuración); menú lateral en escritorio.
- Listados: tarjetas en celular, tablas en escritorio. Nunca scroll horizontal de página.
- Formularios en una columna en celular; teclado numérico (`inputmode="decimal"`) para montos y `tel` para teléfonos.
- Acciones principales siempre al alcance del pulgar; objetivos táctiles ≥ 44 px.
- Formato peruano: `S/ 1,234.56`, fechas `dd/MM/yyyy`, semana desde lunes.
- Colores de estado consistentes: vencido (rojo), hoy (ámbar), próximo (azul), pagado (verde), siempre acompañados de texto o ícono (no solo color).
- Estados de carga, vacío y error en cada pantalla.
- PWA: manifest, íconos, instalación; sin modo offline completo en el MVP (solo caché de la app).

## 5. Seguridad

- HTTPS obligatorio, HSTS, CORS restringido al dominio del frontend.
- Rate limiting en login y en la API de resumen.
- Bloqueo tras intentos fallidos de login.
- Archivos: validación de tipo real (magic bytes) y tamaño (máx. 10 MB), nombre aleatorio, descarga solo por endpoint autorizado del mismo tenant.
- Secretos fuera del repositorio (user-secrets en desarrollo, Azure Key Vault en producción; Managed Identity para que la API acceda a Azure SQL, Blob Storage y Key Vault sin contraseñas).
- Encabezados de seguridad (CSP, X-Content-Type-Options, etc.).
- Sin datos personales (DNI, teléfono) en logs ni en URLs.

## 6. Estrategia de pruebas

| Nivel | Qué cubre | Meta |
|---|---|---|
| Unitarias de dominio | Cronograma, redondeo, aplicación de pagos, prórroga, renovación, vencimientos; todos los casos de la sección 7 de la especificación | ≥ 90% de cobertura en Domain |
| Aplicación | Handlers y validadores | Casos felices y de error |
| Integración | Endpoints con SQL Server real (Testcontainers), aislamiento de tenant, concurrencia | Todos los endpoints |
| E2E | Flujos HU-01 a HU-10 en Playwright, en viewports 360×800, 390×844, 768×1024, 1366×768 y 1920×1080 | Flujos críticos verdes en todos los viewports |
| Visual/responsive | Sin overflow horizontal, capturas por viewport | Sin regresiones |

## 7. Despliegue en Azure (referencial)

- Desarrollo local: docker-compose con API, web, SQL Server y Azurite.
- Producción:
  - **API:** Azure App Service (Linux, .NET 10) o Azure Container Apps.
  - **Frontend:** Azure Static Web Apps.
  - **Base de datos:** Azure SQL Database (nivel básico o serverless para empezar barato), con backups automáticos y retención configurada.
  - **Archivos:** Azure Blob Storage con contenedor privado; descargas solo a través de la API.
  - **Secretos:** Azure Key Vault + Managed Identity.
  - **Monitoreo:** Application Insights.
- Configuración por variables de entorno / App Settings; migraciones aplicadas en el pipeline de despliegue.
- Infraestructura como código (Bicep) en una fase posterior al MVP.

## 8. Datos semilla de desarrollo

- 2 tenants de ejemplo (para probar aislamiento).
- Por tenant: ~20 clientes ficticios y préstamos que cubran todas las modalidades, pagos parciales, adelantos, atrasos, prórrogas y una renovación.
- Usuario de prueba por tenant con credenciales solo para desarrollo, documentadas en el README local.
