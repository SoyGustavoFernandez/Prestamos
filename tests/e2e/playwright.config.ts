import { defineConfig } from '@playwright/test';

// Navegadores en node_modules (ver instalar-navegadores.mjs); los workers heredan la variable.
process.env.PLAYWRIGHT_BROWSERS_PATH ??= '0';

const BASE = process.env.E2E_BASE_URL ?? 'http://127.0.0.1:4280';

const viewports = [
  { width: 360, height: 800, movil: true },
  { width: 390, height: 844, movil: true },
  { width: 768, height: 1024, movil: false },
  { width: 1366, height: 768, movil: false },
  { width: 1920, height: 1080, movil: false },
];

/**
 * Pruebas funcionales HU-01 a HU-14 (`specs/`) en los 5 viewports.
 * Las revisiones responsive tienen su propia configuración (`playwright.responsive.config.ts`).
 * `E2E_VIEWPORT=360x800` ejecuta un solo viewport (para dividir la suite en paralelo).
 */
const solo = process.env.E2E_VIEWPORT;

export default defineConfig({
  testDir: './specs',
  fullyParallel: true,
  workers: Number(process.env.E2E_WORKERS ?? 2),
  retries: 0,
  timeout: 120_000,
  expect: { timeout: 20_000 },
  reporter: [['list'], ['json', { outputFile: `resultados/funcional${solo ? '-' + solo : ''}.json` }]],
  outputDir: `resultados/artefactos${solo ? '-' + solo : ''}`,
  use: {
    baseURL: BASE,
    locale: 'es-PE',
    timezoneId: 'America/Lima',
    trace: 'retain-on-failure',
    screenshot: 'only-on-failure',
    acceptDownloads: true,
  },
  projects: viewports
    .map((v) => ({
      name: `${v.width}x${v.height}`,
      use: { browserName: 'chromium' as const, viewport: { width: v.width, height: v.height }, hasTouch: v.movil },
    }))
    .filter((p) => !solo || p.name === solo),
});
