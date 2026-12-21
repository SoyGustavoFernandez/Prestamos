# Revisión UX / responsive

Fecha: 21/12/2026. Alcance: docs/01 §6 y docs/03 §4, con datos semilla, sobre `http://localhost:4280`.

## Qué se verifica

`tests/e2e/responsive/revision-ux.spec.ts` recorre acceso, registro, tablero, clientes (lista, vacío, alta, validación, detalle, edición), préstamos (lista, nuevo con vista previa, detalle por modalidad y estado), diálogos, pagar, calendario, renovar, prórroga, configuración y subpáginas, y los estados de carga y error. Viewports: 320x640, 360x800, 390x844, 768x1024, 1366x768 y 1920x1080.

En cada pantalla mide: scroll horizontal y elementos fuera del viewport, texto recortado, objetivos táctiles de al menos 44 px (en campos Material se mide la caja completa del campo), axe-core (WCAG 2.0/2.1 A y AA, incluido contraste), foco visible con Tab (14 pasos, en las pantallas principales) y tablas convertidas en tarjetas bajo 600 px.

`tests/e2e/responsive/pwa.spec.ts` verifica manifest, íconos (tamaño real), service worker activo e instalabilidad (CDP).

```bash
cd tests/e2e
npx playwright test -c playwright.responsive.config.ts
```

Si la versión instalada de Playwright pide un Chromium que no está descargado, `npx playwright install chromium` o la variable `UX_CHROMIUM` con la ruta de uno existente. Las capturas quedan en `docs/capturas/<viewport>/` (se limitan a 2,5 pantallas de alto) y el detalle en `tests/e2e/test-results/responsive-<viewport>.json`.

## Hallazgos corregidos

| # | Hallazgo | Corrección |
|---|---|---|
| 1 | Foco por teclado apenas perceptible en botones y enlaces (todas las pantallas) | Contorno `:focus-visible` de 3 px (`styles.scss`) |
| 2 | Calendario: días de 40x40 px | Calendario emergente de hasta 336 px, también a 320 px |
| 3 | Botones del calendario en inglés ("Open calendar") en pagar, prórroga y diálogo | Se importan las directivas del datepicker en lugar del módulo, que reemplazaba las etiquetas en español |
| 4 | Ícono de aviso cortado en mensajes de error largos (320 y 360 px) | `.mat-icon` no se encoge |
| 5 | Tarjetas de una columna muy altas en celular (tablero de unas 17 pantallas) | Tarjetas compactas en dos columnas en tablero, clientes, préstamos, cuotas, pagos y vista previa |
| 6 | Escritorio: la celda de acciones (flex) desalineaba las líneas de las tablas | La celda vuelve a ser `table-cell` |
| 7 | Configuración a 320 px: el botón de quitar tasa caía debajo del campo | Fila sin salto, el campo cede ancho |
| 8 | Plantilla de contrato: marcadores y descripciones mezclados en la misma línea | Rejilla con cada descripción bajo su botón |
| 9 | El manifest forzaba orientación vertical en tablet y escritorio | `orientation: any` |

Sin cambios de `data-testid`.

## Observaciones sin corregir

- El tablero no pagina ni agrupa: con muchos cobros sigue siendo largo. Sugerencia para el backlog: agrupar por cliente o plegar "Próximos 7 días".
- Las tarjetas de préstamo dentro del detalle del cliente repiten el nombre del cliente.

## No verificado

- Dispositivos reales, Safari/iOS y Firefox (solo Chromium sin interfaz, con `hasTouch`).
- Lector de pantalla, zoom de texto al 200 % y teclado virtual abierto.
- Instalación real en Android, iOS o escritorio (solo criterios de instalabilidad).
- Rendimiento del tablero con 1.000 préstamos.
