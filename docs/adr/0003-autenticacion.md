# ADR 0003 — Autenticación: Identity + JWT + refresh en cookie

**Estado:** aceptado (20/12/2026).

**Decisión.** ASP.NET Core Identity (`IdentityUserContext`, rol como propiedad). Access token HS256 de 15 min que la SPA guarda en memoria. Refresh token opaco (32 bytes) en cookie HttpOnly, SameSite=Strict, `Path=/api/v1/auth`; en la base solo su SHA-256, rotativo, con revocación de la familia si se reutiliza uno rotado (gracia de 30 s para pestañas concurrentes). Bloqueo tras 5 fallos; rate limit en registro y login.

**CSRF.** La cookie solo sirve para `refresh` y `logout`, es SameSite=Strict y el resto exige cabecera `Authorization`.

**Mismo origen.** nginx (compose) y el proxy de `ng serve` publican `/api` junto a la app: sin CORS. En producción (Static Web Apps + API separada) habrá que enlazar el backend al mismo origen o configurar CORS y revisar SameSite.

**Producción.** `Jwt:Key` en Key Vault; `Auth:RefreshCookieSecure=true` (valor por defecto).
