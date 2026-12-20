# Progreso

**Fase actual:** 4 - QA y revisión responsive (PAUSADA el 20/12/2026 por límite de uso; se retoma el martes).

## Hechas
- Fase 0: repositorio, rama `feature/mvp`, subagentes.
- Fase 1: `docs/backlog.md` y decisiones funcionales.
- Fase 2: esqueleto .NET 10 + Angular 21, docker compose, CI, contrato de API.
- Fase 3: backend (155 pruebas en verde, cobertura Domain 93.35 %) y frontend (15 pruebas unitarias, build y lint limpios). Commiteado.

## En curso al pausar (trabajo parcial SIN commitear en el árbol de trabajo)
- qa-tester: E2E Playwright en `tests/e2e`, pruebas adicionales y `docs/reporte-qa.md`.
- ux-responsive: revisión en 5 viewports, capturas en `docs/capturas/`, `docs/revision-ux.md` y correcciones en `web/`.
- Ambos agentes fueron detenidos a mitad de tarea: al retomar, revisar `git status`, compilar y volver a lanzarlos pidiéndoles que continúen desde lo existente.

## Pendientes
- Terminar fase 4 y ciclo de corrección.
- Fase 5: revisión de seguridad.
- Fase 6: README, guía de uso, CLAUDE.md, verificación final, `docs/INFORME-FINAL.md` y notificación de Windows.

## Entorno
- Stack local levantado con `docker compose -p prestamos` (web 4280, api 5180). Para bajarlo: `docker compose -p prestamos down`.
