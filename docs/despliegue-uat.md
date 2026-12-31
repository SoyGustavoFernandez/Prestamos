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

Un push a la rama `uat` ejecuta `.github/workflows/deploy-uat.yml`: CI, imagen en `ghcr.io` y actualización de la Container App.

```powershell
git push origin HEAD:uat
```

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
5. Publicar con el push a `uat`.
6. Si *Log in to Azure* falla por el *subject*, copiar el que muestra el aviso "OIDC subject" del workflow y ejecutar:

   ```powershell
   ./infra/setup-uat.ps1 -Subject "<subject>"
   ```

7. Con el pipeline en verde, borrar el registro provisional:

   ```powershell
   az acr delete --subscription 7be37ef8-b0a2-4498-9f97-dae402943c21 -g rg-prestamos-uat -n acrprestamosuatgfs --yes
   ```

## Infraestructura

`infra/setup-uat.ps1` crea los recursos. No guarda ni muestra secretos: la contraseña de SQL y la clave JWT se generan al crear la aplicación y quedan solo como secretos suyos.

## Quitar el ambiente

Borrar el grupo `rg-prestamos-uat` elimina todos sus recursos y **sus datos**.
