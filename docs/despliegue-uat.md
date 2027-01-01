# Ambiente de pruebas en Azure (UAT)

Suscripción **Azure for Students**, región `brazilsouth`. Todo es propio de Préstamos, en el grupo `rg-prestamos-uat`; no se comparte nada con otros proyectos.

| Recurso | Nombre | Coste |
|---|---|---|
| Container Apps Environment (Express) | `cae-prestamos-uat` | Sin coste propio |
| Container App (API y web en una imagen) | `ca-prestamos`, 0.25 vCPU / 0.5 GiB, de 0 a 1 réplica | Dentro de la franquicia mensual gratuita |
| Azure SQL Database, oferta gratuita | `sql-prestamos-uat-gfs` / `Prestamos` | 0; si se agota la cuota del mes, se pausa |
| Storage Account (contratos) | `stprestamosuatgfs`, Standard LRS | Céntimos al mes |
| Log Analytics | `log-prestamos-uat`, tope 0.1 GB al día | 0 dentro de la franquicia |
| Identidad de despliegue | `id-prestamos-github`, solo sobre este grupo | 0 |
| Registro de imágenes provisional | `acrprestamosuatgfs`, Basic | Unos 5 USD al mes: **borrar** cuando publique el pipeline |

## Diferencias con el desarrollo local

- Una sola imagen (`src/Prestamos.Api/Dockerfile.publicar`): la API sirve la aplicación Angular desde `wwwroot`. El entorno Express no admite contenedores auxiliares, y así el límite de peticiones ve la IP real del usuario.
- Los archivos van a Blob Storage con cadena de conexión guardada como secreto de la Container App (no con Managed Identity, como preveía el ADR 0005).
- Las migraciones se aplican al arrancar la API.
- Sin datos semilla. El primer usuario se crea en `/registro`.
- El registro es público: cualquiera que conozca la URL puede crear una cuenta.

## Publicar

`.github/workflows/deploy.yml` ejecuta la CI, sube la imagen a `ghcr.io` y actualiza la Container App del ambiente según la rama. Este documento describe los recursos de QA (antes UAT, conservan sus nombres).

| Rama | Ambiente de GitHub | Grupo y aplicación en Azure | Dirección |
|---|---|---|---|
| `qa` | `qa` | `rg-prestamos-uat` / `ca-prestamos` | https://prestamosqa.kompila.pe |
| `main` | `production` | `rg-prestamos-prod` / `ca-prestamos-prod` | https://prestamos.kompila.pe |

### Antes del primer despliegue

1. GitHub → Settings → Environments: crear `qa` y `production`. En cada uno, *Deployment branches*: solo `qa` y solo `main`. En `production`, añadir *Required reviewers* si se quiere aprobar cada publicación.
2. En cada ambiente definir la variable `APP_URL` con su dirección. `GOOGLE_CLIENT_ID`, `SMTP_*` pueden seguir en el repositorio si son iguales para ambos.
3. El *subject* OIDC ahora identifica el ambiente y no la rama. Para QA:

   ```powershell
   az identity federated-credential create --subscription 7be37ef8-b0a2-4498-9f97-dae402943c21 -g rg-prestamos-uat --identity-name id-prestamos-github -n gh-qa --issuer https://token.actions.githubusercontent.com --subject "repo:SoyGustavoFernandez@44619972/Prestamos@1507752079:environment:qa" --audiences api://AzureADTokenExchange
   ```

4. Producción todavía **no tiene recursos en Azure**. Se crean desde [Azure Cloud Shell](https://shell.azure.com) (PowerShell), subiendo `infra/setup-azure.ps1`, con la etiqueta de una imagen ya publicada por el workflow:

   ```powershell
   ./setup-azure.ps1 -Environment production -Image ghcr.io/soygustavofernandez/prestamos:<sha>
   ```

5. Copiar el `AZURE_CLIENT_ID` que muestra el script en la variable del mismo nombre del ambiente `production`.
6. `prestamos.kompila.pe` muestra hoy una página de «Muy pronto» desde Cloudflare: apuntarlo a la aplicación de producción al final, con la misma configuración que usa QA.

## Panel del dueño

Secreto `OWNER_EMAIL` (de repositorio si es el mismo en ambos ambientes) con el correo del dueño. La cuenta debe tener el correo verificado: entrar con Google lo verifica. Los límites del plan gratuito empiezan en 999999 (sin límite) y se cambian en el panel de cada ambiente.

## Antes de abrir producción

- **Credenciales:** por decisión del dueño, QA y producción usan la misma cuenta y contraseña de correo (secretos de repositorio `SMTP_*`). La base, la clave JWT y el almacenamiento son propios de cada ambiente.
- **Crédito de Azure for Students:** al agotarse, la suscripción se desactiva y ambos ambientes dejan de funcionar. Crear el aviso en el portal: Cost Management → Budgets, y revisar el saldo en https://www.microsoftazuresponsorships.com. 
- **Términos de la suscripción:** confirmar si permite cobrar por el servicio; si no, producción necesita otra suscripción (`-Subscription` en `setup-azure.ps1`).
- **Entornos de Container Apps:** las suscripciones de estudiante pueden limitar cuántos se crean; si el script falla al crear el de producción, revisar ese límite.
- **Resumen diario por correo:** con 0 réplicas mínimas sale cuando la aplicación despierta. Para que llegue a las 7:00 hace falta al menos 1 réplica (tiene costo) o una llamada programada que la despierte.
- **Legal:** revisar `/terminos` y `/privacidad`, que son borradores.

## Acceso con Google

Definir en GitHub la variable de repositorio `GOOGLE_CLIENT_ID` (Settings → Secrets and variables → Actions → Variables); el despliegue la pasa a la Container App. La URL publicada debe estar en los orígenes autorizados del cliente OAuth.

## Recuperar la contraseña

El despliegue activa la opción solo si están los cuatro valores en GitHub (Settings → Secrets and variables → Actions):

| Nombre | Tipo | Valor |
|---|---|---|
| `APP_URL` | variable | Dirección pública, con `https://` |
| `SMTP_HOST` | variable | `smtp.gmail.com` |
| `SMTP_USER` | secreto | Cuenta que envía |
| `SMTP_PASSWORD` | secreto | Contraseña de aplicación |

La clave se guarda como secreto `smtp-password` de la Container App. Se usa el puerto 587. Quitar un valor no borra la configuración ya aplicada en Azure.

## Preparación única

1. Crear en GitHub, con la cuenta `soygustavofernandez`, el repositorio `Prestamos`, vacío. Hoy es **público**.
2. Subir las ramas:

   ```powershell
   git remote add origin git@github.com-personal:SoyGustavoFernandez/Prestamos.git
   ```

   ```powershell
   git push -u origin main feature/mvp
   ```

3. Solo si el repositorio y la imagen pasan a ser privados: crear un token para que Azure la descargue: GitHub → Settings → Developer settings → Personal access tokens → **Tokens (classic)** → solo el permiso `read:packages`.
4. En ese caso, guardarlo en el repositorio: Settings → Secrets and variables → Actions → New repository secret, nombre `GHCR_TOKEN`.
5. Publicar con el push a `qa`.
6. Si *Log in to Azure* falla por el *subject*, copiar el que muestra el aviso "OIDC subject" del workflow y ejecutar:

   ```powershell
   ./infra/setup-azure.ps1 -Environment qa -Subject "<subject>"
   ```

7. Con el pipeline en verde, borrar el registro provisional:

   ```powershell
   az acr delete --subscription 7be37ef8-b0a2-4498-9f97-dae402943c21 -g rg-prestamos-uat -n acrprestamosuatgfs --yes
   ```

## Infraestructura

`infra/setup-azure.ps1` crea los recursos de cada ambiente. No guarda ni muestra secretos: la contraseña de SQL y la clave JWT se generan al crear la aplicación y quedan solo como secretos suyos.

## Quitar el ambiente

Borrar el grupo `rg-prestamos-uat` elimina todos sus recursos y **sus datos**.
## Detrás de Cloudflare

La API toma la IP del usuario de `CF-Connecting-IP` solo cuando la conexión llega desde las redes publicadas por Cloudflare (`IpCloudflare.cs`). Si Cloudflare las cambia, actualizar la lista.
