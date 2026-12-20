# ADR 0005 — Almacenamiento de archivos privados

**Estado:** aceptado (20/12/2026).

**Decisión.** Puerto `IAlmacenamientoArchivos` con dos adaptadores: `AzureBlob` (Azurite en compose, Blob Storage en Azure) y `Local` (disco). Rutas `{tenantId}/{guid}.{ext}`; abrir una ruta de otro tenant devuelve `null`. Contenedor sin acceso público; se descarga solo por endpoints autorizados. La validación por magic bytes y tamaño corresponde al caso de uso que sube el archivo.

**Producción.** Sustituir la cadena de conexión por `DefaultAzureCredential` (Managed Identity) antes de desplegar.
