import { expect, test } from '@playwright/test';

/** PWA (docs/01 §6): manifest, íconos, service worker e instalabilidad. Basta un viewport. */
test.use({ serviceWorkers: 'allow' });

test('manifest, íconos y service worker', async ({ page, request }, info) => {
  test.skip(info.project.name !== '390x844', 'se verifica una sola vez');
  await page.goto('/login');
  await expect(page.locator('link[rel=manifest]')).toHaveAttribute('href', 'manifest.webmanifest');
  await expect(page.locator('link[rel=apple-touch-icon]')).toHaveCount(1);
  await expect(page.locator('meta[name=theme-color]')).toHaveCount(1);

  const manifest = await (await request.get('/manifest.webmanifest')).json();
  expect(manifest.name).toBeTruthy();
  expect(manifest.short_name).toBeTruthy();
  expect(manifest.display).toBe('standalone');
  expect(manifest.start_url).toBeTruthy();
  // La app se usa también en tablet y escritorio: no se debe forzar la orientación.
  expect(manifest.orientation ?? 'any').toBe('any');
  const tamanos = manifest.icons.map((i: { sizes: string }) => i.sizes);
  expect(tamanos).toEqual(expect.arrayContaining(['192x192', '512x512']));
  for (const icono of manifest.icons) {
    const r = await request.get(`/${icono.src}`);
    expect(r.status(), icono.src).toBe(200);
    expect(r.headers()['content-type']).toContain('image/png');
    const png = await r.body();
    expect(`${png.readUInt32BE(16)}x${png.readUInt32BE(20)}`, icono.src).toBe(icono.sizes);
  }

  const activo = await page.evaluate(async () => {
    const reg = await Promise.race([
      navigator.serviceWorker.ready,
      new Promise<null>((r) => setTimeout(() => r(null), 45_000)),
    ]);
    return !!reg?.active;
  });
  expect(activo, 'service worker activo').toBe(true);

  const cdp = await page.context().newCDPSession(page);
  const { installabilityErrors } = await cdp.send('Page.getInstallabilityErrors');
  // "in-incognito" es propio del contexto efímero de la prueba, no de la app.
  expect(installabilityErrors.map((e) => e.errorId).filter((e) => e !== 'in-incognito')).toEqual([]);
});
