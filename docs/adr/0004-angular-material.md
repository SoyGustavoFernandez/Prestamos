# ADR 0004 — Frontend: Angular 21 con Angular Material

**Estado:** aceptado (20/12/2026).

**Contexto.** docs/03 permite Material o Tailwind. El uso principal es desde el celular, con formularios, diálogos y fechas, y se exige WCAG 2.1 AA.

**Decisión.** Angular 21 (standalone, signals, sin zone.js) con Angular Material (M3): componentes accesibles (foco, teclado, datepicker, bottom sheet) ya resueltos; el layout se hace con CSS grid/flex propio. PWA con `@angular/pwa`, solo caché de la app (nunca respuestas de `/api`). Sin recursos externos (fuentes e íconos locales) para cumplir la CSP. Lint con angular-eslint; pruebas unitarias con Vitest (por defecto en Angular 21).

**Alternativa.** Tailwind: más libertad visual, pero accesibilidad de diálogos y selectores a cargo propio.
