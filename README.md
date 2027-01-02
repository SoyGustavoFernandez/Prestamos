# Kompila Préstamos: sistema de control de préstamos

Aplicación web (PWA) para prestamistas: clientes, préstamos diarios, semanales, mensuales o a fecha libre, pagos, prórrogas, renovaciones, contratos en PDF y recordatorios por WhatsApp. Varios negocios comparten la instalación sin ver los datos de los demás.

- Guía para el prestamista: [docs/guia-de-uso.md](docs/guia-de-uso.md)
- Especificación y diseño: [docs/](docs/) (especificación, modelo de dominio, arquitectura, [contrato de API](docs/contrato-api.md), [decisiones](docs/decisiones.md), [ADRs](docs/adr/))
- Calidad: [reporte de QA](docs/reporte-qa.md), [revisión de seguridad](docs/revision-seguridad.md), [revisión UX](docs/revision-ux.md)

## Requisitos

| Herramienta | Versión probada | Para qué |
|---|---|---|
| Docker Engine / Docker Compose | 29.7.2 / v5.5.0 | Levantar todo; pruebas de integración |
| .NET SDK | 10.0.303 (`global.json` admite parches 10.0.3xx posteriores) | API y pruebas sin Docker |
| Node.js / npm | 20.19.4 / 10.8.2 (Angular 21 exige 20.19+, 22.12+ o 24+) | Web y pruebas E2E |

Para solo usar la aplicación basta Docker. Con Node 20, `npm ci` muestra un aviso `EBADENGINE` (paquete `tar` de las herramientas de Angular) que no impide compilar.

## Levantar con Docker Compose

```bash
docker compose up -d --build --wait
```

(`docker compose up` hace lo mismo en primer plano.) No hace falta `.env`; copie `.env.example` a `.env` solo para cambiar puertos o claves de desarrollo.

| Servicio | Dirección (solo `127.0.0.1`) |
|---|---|
| Web | http://localhost:4280 |
| API | http://localhost:5180 (`/health`, `/health/ready`, OpenAPI en `/openapi/v1.json`) |
| SQL Server 2022 | `localhost,14333` |
| Azurite | 10000 (blobs), 10001, 10002 |

La API aplica las migraciones y carga los datos de demostración al arrancar.

```bash
docker compose ps
docker compose logs api
docker compose down          # detiene y conserva los datos
```

`docker compose down -v` además borra la base de datos y los archivos.

## Credenciales de desarrollo

Ficticias y públicas, solo para esta máquina. Definidas en `src/Prestamos.Infrastructure/Persistence/SembradorDemo.cs`.

| Negocio de demostración | Correo | Contraseña |
|---|---|---|
| Créditos Demo Norte | `demo.norte@prestamos.test` | `Dev-Only-Demo-2026` |
| Préstamos Demo Sur | `demo.sur@prestamos.test` | `Dev-Only-Demo-2026` |

También se puede crear una cuenta nueva desde «Crear una cuenta». Tras 5 contraseñas erradas la cuenta se bloquea 15 minutos.

La contraseña de SQL Server (usuario `sa`) y la clave JWT de desarrollo están en `docker-compose.yml` y `.env.example`.

## Acceso con Google

Se activa con el ID de cliente OAuth (es público; no se usa el secreto). En [Google Cloud Console](https://console.cloud.google.com/auth/clients): crear un proyecto, configurar la pantalla de consentimiento (externa) y crear un cliente de tipo **Aplicación web** con estos *orígenes de JavaScript autorizados*: `http://localhost`, `http://localhost:4280` y la URL publicada. No hacen falta URI de redirección.

Copie `.env.example` a `.env`, ponga `GOOGLE_CLIENT_ID=...` y ejecute `docker compose up -d`. En el ambiente publicado la variable es `Auth__Google__ClientId`. Sin ella no aparece el botón.

## Sin Docker para la API y la web

La API sigue necesitando SQL Server. Lo más simple es usar el del compose:

```bash
docker compose up -d sqlserver
```

API (perfil `http`: `Development`, puerto 5180, archivos en disco en `.local-storage`, migraciones y semilla activas). En PowerShell:

```powershell
$env:ConnectionStrings__Prestamos='Server=127.0.0.1,14333;Database=Prestamos;User Id=sa;Password=Dev_Only_Passw0rd!;TrustServerCertificate=True'
dotnet run --project src/Prestamos.Api
```

En bash:

```bash
export ConnectionStrings__Prestamos='Server=127.0.0.1,14333;Database=Prestamos;User Id=sa;Password=Dev_Only_Passw0rd!;TrustServerCertificate=True'
dotnet run --project src/Prestamos.Api
```

La variable es necesaria en Windows: `appsettings.Development.json` usa `localhost`, que se resuelve primero a `::1`, y el compose publica SQL Server solo en `127.0.0.1` (sin ella la API falla con el error SQL 258).

Web, en otra terminal (http://localhost:4200; `proxy.conf.json` reenvía `/api` y `/health` a `localhost:5180`):

```bash
cd web/prestamos-web
npm ci
npm start
```

Si los contenedores `api` y `web` están activos, el puerto 5180 está ocupado: deténgalos con `docker compose stop api web`, o use otro puerto para la API con `dotnet run --project src/Prestamos.Api -- --urls http://localhost:5181` (y ajuste `proxy.conf.json`).

## Compilar y probar

```bash
dotnet build Prestamos.slnx
dotnet test Prestamos.slnx                      # unitarias e integración (necesita Docker)
dotnet test tests/Prestamos.Domain.Tests        # solo dominio
dotnet test tests/Prestamos.Application.Tests   # solo aplicación
dotnet test tests/Prestamos.Domain.Tests --collect:"XPlat Code Coverage"
```

Las pruebas de integración crean sus propios contenedores de SQL Server y Azurite (Testcontainers); no usan los del compose. Tardan unos minutos.

En `web/prestamos-web`:

```bash
npm ci
npm run lint
npm run build
npm test -- --watch=false
```

### Pruebas E2E (Playwright)

Requieren el stack levantado. Cada prueba registra un negocio nuevo, así que hay que subir el límite de registro e inicio de sesión (60 por minuto en el compose). En bash:

```bash
AUTH_RATE_LIMIT=2000 docker compose up -d --wait
cd tests/e2e
npm ci
npm run browsers      # descarga Chromium dentro de node_modules; repetir tras cada npm ci
npm test              # HU-01 a HU-14 en 360x800, 390x844, 768x1024, 1366x768 y 1920x1080
```

En PowerShell, la primera línea es `$env:AUTH_RATE_LIMIT=2000; docker compose up -d --wait; Remove-Item Env:AUTH_RATE_LIMIT`.

Al terminar, `docker compose up -d` (sin la variable) restaura el límite normal.

| Variable | Efecto | Por defecto |
|---|---|---|
| `E2E_VIEWPORT` | Un solo tamaño de pantalla, p. ej. `E2E_VIEWPORT=390x844 npm test` | los cinco |
| `E2E_WORKERS` | Pruebas en paralelo | 2 |
| `E2E_BASE_URL` | Dirección de la web | `http://127.0.0.1:4280` |

### Revisión responsive, accesibilidad y PWA

Usa la cuenta demo Norte y recorre las pantallas en seis tamaños, de 320x640 a 1920x1080.

```bash
cd tests/e2e
UX_SIN_CAPTURAS=1 npm run test:responsive
```

Sin `UX_SIN_CAPTURAS=1` **reemplaza las imágenes de `docs/capturas/`**. En PowerShell: `$env:UX_SIN_CAPTURAS='1'; npm run test:responsive`.

Otras variables: `WEB_URL` (por defecto `http://localhost:4280`), `UX_EMAIL`, `UX_PASSWORD`, `UX_SALIDA` (carpeta de artefactos) y `UX_CHROMIUM` (ruta de un Chromium ya descargado).

## Migraciones

```bash
dotnet tool restore
dotnet ef migrations script --idempotent --project src/Prestamos.Infrastructure --startup-project src/Prestamos.Infrastructure -o migraciones.sql
```

En desarrollo la API migra sola (`Database__MigrateOnStartup`). En producción aplique el script desde el despliegue, con un usuario que pueda cambiar el esquema; la identidad de la API no lo necesita.

## Preparación para Azure

El repositorio **no despliega** en Azure: no hay infraestructura como código ni flujo de publicación. CI (`.github/workflows/ci.yml`) solo compila, prueba y levanta el compose.

### Componentes previstos

| Pieza | Servicio | Notas |
|---|---|---|
| API | App Service (Linux) o Container Apps | Imagen de `src/Prestamos.Api/Dockerfile` (contexto: raíz) |
| Web | Static Web Apps, o el contenedor nginx de `web/` | La web llama a `/api` en su mismo origen: enlace el backend o publique tras un proxy común. No hay CORS y la cookie de sesión es `SameSite=Strict` |
| Base de datos | Azure SQL Database | Con Managed Identity: `Server=tcp:<servidor>.database.windows.net,1433;Database=Prestamos;Authentication=Active Directory Default;Encrypt=True` |
| Archivos | Blob Storage, contenedor privado | Ver pendiente 1 |
| Secretos | Key Vault | Con referencias de Key Vault en la configuración de App Service o Container Apps |

### Variables de entorno en `Production`

Obligatorias:

| Variable | Valor |
|---|---|
| `ASPNETCORE_ENVIRONMENT` | `Production` |
| `Auth__Google__ClientId` | ID de cliente de Google (opcional mientras haya acceso con contraseña) |
| `ConnectionStrings__Prestamos` | Cadena de Azure SQL |
| `Jwt__Key` | Secreto aleatorio propio de 32 bytes o más (Key Vault) |
| `Storage__Provider` | `AzureBlob` (el valor por defecto, `Local`, guarda en el disco del servidor y la API no lo rechaza) |
| `Storage__ConnectionString` | Cadena de la cuenta de almacenamiento (Key Vault) |
| `ForwardedHeaders__Enabled` | `true` si hay un proxy o balanceador delante (lo normal en Azure) |
| `ForwardedHeaders__KnownNetworks__0` (`__1`, …) | Redes CIDR del proxy real |

Recomendadas u opcionales:

| Variable | Valor por defecto |
|---|---|
| `AllowedHosts` | `*`; restrínjalo a su dominio |
| `Https__Redirect` | `false`; `true` si el proxy no redirige a HTTPS |
| `Storage__Container` | `prestamos` (se crea privado) |
| `RateLimiting__AuthPorMinuto` / `RateLimiting__ResumenPorMinuto` / `RateLimiting__SesionPorMinuto` | 10 / 30 / 120 por IP |
| `RateLimiting__NegocioPorMinuto` / `RateLimiting__ArchivosPorMinuto` | 600 / 20 por negocio |
| `Jwt__Issuer`, `Jwt__Audience`, `Jwt__AccessTokenMinutos`, `Jwt__RefreshTokenDias` | `prestamos`, `prestamos-web`, 15, 14 |

Fuera de `Development` y `Testing` la API **no arranca** si detecta la clave JWT de desarrollo, la contraseña SQL de desarrollo, el almacenamiento del emulador, `Seed__Enabled=true` o `Auth__RefreshCookieSecure=false`. Deje `Database__MigrateOnStartup` en `false`.

**ForwardedHeaders:** solo se aceptan `X-Forwarded-For` y `X-Forwarded-Proto`, de un salto (`ForwardLimit=1`), desde las redes declaradas. Sin configurarlo, todos los usuarios comparten el límite de peticiones; con redes demasiado amplias la IP se puede falsificar. Con dos proxies encadenados hay que ajustar el código.

### Pendiente antes de desplegar

1. **Blob Storage con Managed Identity no está implementado**: el código solo admite `Storage__ConnectionString` ([ADR 0005](docs/adr/0005-archivos.md)).
2. La configuración de Key Vault es por referencias de la plataforma; la API no lee Key Vault directamente.
3. Application Insights no está integrado; los logs salen a consola y a `logs/`.
4. Activar en Azure SQL la retención de copias de seguridad (automáticas y cifradas) y en Blob Storage la eliminación temporal (*soft delete*); probar una restauración.
5. Fijar imágenes y acciones de CI por digest, y revisar los riesgos aceptados de la [revisión de seguridad](docs/revision-seguridad.md).
6. QuestPDF se usa con licencia Community: confirmar que su organización cumple las condiciones.

Nada de esta sección se ha probado en Azure.

## Panel del dueño y planes

`OWNER_EMAIL` en `.env` define la única cuenta que ve **Panel** (cuentas registradas, uso y cambio de plan). El correo debe estar verificado.

## Recuperar la contraseña

Se activa al configurar un servidor de correo en `.env` (`SMTP_HOST`, `SMTP_PORT`, `SMTP_USER`, `SMTP_PASSWORD`, `SMTP_FROM`) y `APP_URL`, la dirección con la que se arma el enlace. Sin esto, la opción no aparece.

Con Gmail: active la verificación en dos pasos, cree una contraseña de aplicación y use `SMTP_HOST=smtp.gmail.com`, `SMTP_PORT=587`, `SMTP_USER` con la cuenta y `SMTP_PASSWORD` con esa contraseña. Después, `docker compose up -d`.

En otros ambientes, la configuración equivale a `Correo__Host`, `Correo__Puerto`, `Correo__Usuario`, `Correo__Clave` (como secreto), `Correo__Remitente` y `App__UrlPublica`. En UAT se definen desde GitHub ([docs/despliegue-uat.md](docs/despliegue-uat.md)).
