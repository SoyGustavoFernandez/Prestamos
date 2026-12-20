# ADR 0002 — Aislamiento multi-tenant (RN-01)

**Estado:** aceptado (20/12/2026).

**Decisión.** Base compartida con columna `TenantId`. Toda entidad con `IPerteneceATenant` recibe automáticamente un filtro global de EF Core; al guardar se asigna el tenant actual y se rechaza crear, modificar o borrar entidades de otro (o sin tenant). `ITenantActual` se establece solo desde el JWT, el token de API, el registro o la semilla. Un recurso ajeno responde 404.

**Excepciones.** `Tenant`, `Usuario` y `RefreshToken` se consultan antes de autenticar y no llevan filtro; no hay endpoints que los listen.

**Reglas para quien implemente.** No usar `IgnoreQueryFilters` salvo la búsqueda del token de API por hash. `ExecuteUpdate/ExecuteDelete` y el SQL crudo no pasan por la validación de guardado: en entidades de tenant, usarlos solo sobre consultas filtradas y nunca cambiando `TenantId`.

**Alternativas.** Base o esquema por tenant: más aislamiento, más coste y complejidad de migración.
