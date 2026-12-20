# ADR 0001 — Clean Architecture con CQRS y mediador propio

**Estado:** aceptado (20/12/2026).

**Contexto.** docs/03 pide Clean Architecture + CQRS; MediatR >= 13 tiene licencia comercial.

**Decisión.** Cuatro proyectos: `Domain` (sin dependencias), `Application` (solo Domain; FluentValidation y abstracciones de DI), `Infrastructure`, `Api` (minimal APIs). Mediador propio (`ISender`, `IRequestHandler`, `IPipelineBehavior`) con validación como primer paso; handlers y validadores se registran por escaneo. Los puertos viven en `Application/Abstractions`; EF Core no sale de `Infrastructure`. Cada área de la API es un `IEndpointModule` autodescubierto.

**Consecuencias.** ~60 líneas propias que mantener. Las reglas de dependencia se comprueban con pruebas sobre las referencias de ensamblado.
