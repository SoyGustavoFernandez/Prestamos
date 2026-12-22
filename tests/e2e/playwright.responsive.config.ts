import { defineConfig } from '@playwright/test';

// Navegadores en node_modules (ver instalar-navegadores.mjs); los workers heredan la variable.
process.env.PLAYWRIGHT_BROWSERS_PATH ??= '0';

/** Revisión UX/responsive: un proyecto por viewport (docs/03 §4 + 320 px). Un solo worker: la sesión usa un refresh token rotativo. */
export const viewports = [
  { name: '320x640', width: 320, height: 640 },
  { name: '360x800', width: 360, height: 800 },
  { name: '390x844', width: 390, height: 844 },
  { name: '768x1024', width: 768, height: 1024 },
  { name: '1366x768', width: 1366, height: 768 },
  { name: '1920x1080', width: 1920, height: 1080 },
];

export default defineConfig({
  testDir: './responsive',
  testMatch: /.*\.spec\.ts/,
  timeout: 900_000,
  workers: 1,
  fullyParallel: false,
  reporter: [['list']],
  outputDir: process.env.UX_SALIDA ?? 'test-results/responsive',
  use: {
    baseURL: process.env.WEB_URL ?? 'http://localhost:4280',
    locale: 'es-PE',
    timezoneId: 'America/Lima',
    serviceWorkers: 'block',
    // UX_CHROMIUM: usar un Chromium ya descargado si no coincide con el de la versión instalada de Playwright.
    launchOptions: process.env.UX_CHROMIUM ? { executablePath: process.env.UX_CHROMIUM } : {},
  },
  projects: viewports.map((v) => ({
    name: v.name,
    use: { viewport: { width: v.width, height: v.height }, hasTouch: v.width < 1024 },
  })),
});
