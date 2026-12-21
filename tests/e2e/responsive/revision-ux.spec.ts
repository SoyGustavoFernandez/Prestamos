import { expect, test, type Page, type BrowserContext } from '@playwright/test';
import { mkdirSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';

import { axe, medirFoco, medirOverflow, medirRecortes, medirTablas, medirTactiles, type Hallazgo } from './medidas';

/**
 * Revisión UX/responsive (docs/01 §6, docs/03 §4). Recorre todas las pantallas en el viewport del proyecto,
 * mide overflow horizontal, recortes, objetivos táctiles >= 44 px, axe-core (WCAG A/AA), foco por teclado y
 * tablas→tarjetas, guarda una captura por pantalla en docs/capturas/<viewport>/ y deja los hallazgos en
 * test-results/responsive-<viewport>.json. Falla si hay algún hallazgo bloqueante.
 */
const RAIZ = join(__dirname, '..', '..', '..');
const CORREO = process.env.UX_EMAIL ?? 'demo.norte@prestamos.test';
const CLAVE = process.env.UX_PASSWORD ?? 'Dev-Only-Demo-2026';
const QUIERE_CAPTURAS = process.env.UX_SIN_CAPTURAS !== '1';

test.describe.configure({ mode: 'serial' });

test('revisión de todas las pantallas', async ({ browser, viewport }, info) => {
  const vp = info.project.name;
  const ancho = viewport!.width;
  const carpeta = join(RAIZ, 'docs', 'capturas', vp);
  if (QUIERE_CAPTURAS) mkdirSync(carpeta, { recursive: true });
  mkdirSync(join(__dirname, '..', 'test-results'), { recursive: true });

  const hallazgos: Hallazgo[] = [];
  const resumen: Record<string, unknown>[] = [];
  let n = 0;

  const opciones = { viewport: viewport!, hasTouch: ancho < 1024, locale: 'es-PE', timezoneId: 'America/Lima', serviceWorkers: 'block' as const };

  /** Captura de viewport agrandado hasta el contenido (máx. 2,5 pantallas): la navegación fija queda al pie. */
  async function capturar(page: Page, nombre: string) {
    const v = page.viewportSize()!;
    // La prueba de foco deja la página desplazada; con un diálogo o calendario abierto no se toca el scroll.
    await page.evaluate(() => {
      if (document.querySelector('.cdk-overlay-pane')) return;
      (document.activeElement as HTMLElement | null)?.blur();
      window.scrollTo(0, 0);
    });
    const alto = await page.evaluate(() => document.documentElement.scrollHeight);
    const nuevo = Math.min(Math.max(alto, v.height), Math.round(v.height * 2.5));
    if (nuevo !== v.height) await page.setViewportSize({ width: v.width, height: nuevo });
    await page.screenshot({ path: join(carpeta, `${nombre}.png`), scale: 'css', animations: 'disabled' });
    if (nuevo !== v.height) await page.setViewportSize(v);
  }

  async function revisar(page: Page, pantalla: string, o: { foco?: boolean; sinAxe?: boolean; tactilesMin?: number } = {}) {
    await page.waitForLoadState('networkidle').catch(() => undefined);
    await page.waitForFunction(() => !document.querySelector('[data-testid=estado-cargando]'), null, { timeout: 8000 }).catch(() => undefined);
    await page.evaluate(() => document.fonts.ready.then(() => undefined));
    await page.waitForTimeout(250);
    const nombre = `${String(++n).padStart(2, '0')}-${pantalla}`;
    const r: Record<string, unknown> = { pantalla: nombre };
    const add = (tipo: string, lista: string[]) => lista.forEach((d) => hallazgos.push({ pantalla: nombre, tipo, detalle: d }));

    const overflow = await medirOverflow(page);
    add('overflow', overflow);
    const recortes = await medirRecortes(page);
    add('recortado', recortes);
    const tactiles = await medirTactiles(page, o.tactilesMin ?? 44);
    add('tactil', tactiles);
    if (ancho < 600) {
      const t = await medirTablas(page);
      add('tabla', t.detalle);
      r.tablas = t.tablas;
    }
    if (!o.sinAxe) {
      const v = await axe(page);
      v.forEach((x) => add(`axe:${x.id}(${x.impacto})`, x.nodos));
    }
    if (o.foco) add('foco', await medirFoco(page));
    r.overflow = overflow.length;
    r.tactiles = tactiles.length;
    resumen.push(r);
    if (QUIERE_CAPTURAS) await capturar(page, nombre);
    guardar();
    return nombre;
  }

  const salida = join(__dirname, '..', 'test-results', `responsive-${vp}.json`);
  const guardar = () => writeFileSync(salida, JSON.stringify({ vp, resumen, hallazgos }, null, 1));

  const consola: string[] = [];
  function vigilar(page: Page) {
    page.on('console', (m) => {
      if (m.type() === 'error') consola.push(`${page.url()} :: ${m.text().slice(0, 160)}`);
    });
    page.on('pageerror', (e) => consola.push(`${page.url()} :: excepción ${e.message.slice(0, 160)}`));
  }

  // ---------- Pantallas públicas (contexto sin sesión) ----------
  const anonimo: BrowserContext = await browser.newContext(opciones);
  const pa = await anonimo.newPage();
  vigilar(pa);
  await pa.goto('/login');
  await pa.getByTestId('login-email').waitFor();
  await revisar(pa, 'login', { foco: true });
  await pa.getByTestId('login-enviar').click();
  await revisar(pa, 'login-validacion');
  await pa.getByTestId('login-email').fill('nadie@prestamos.test');
  await pa.getByTestId('login-password').fill('incorrecta');
  await pa.route('**/api/v1/auth/login', (r) => r.fulfill({ status: 401, contentType: 'application/problem+json', body: JSON.stringify({ title: 'No autenticado', detail: 'Correo o contraseña incorrectos, o cuenta bloqueada temporalmente.', code: 'credenciales_invalidas', status: 401 }) }));
  await pa.getByTestId('login-enviar').click();
  await pa.waitForTimeout(400);
  await revisar(pa, 'login-error');
  await pa.goto('/registro');
  await pa.getByTestId('registro-negocio').waitFor();
  await revisar(pa, 'registro', { foco: true });
  await anonimo.close();

  // ---------- Sesión ----------
  const ctx = await browser.newContext(opciones);
  const page = await ctx.newPage();
  vigilar(page);
  for (let intento = 0; intento < 4; intento++) {
    await page.goto('/login');
    await page.getByTestId('login-email').fill(CORREO);
    await page.getByTestId('login-password').fill(CLAVE);
    await page.getByTestId('login-enviar').click();
    try {
      await page.waitForURL((u) => u.pathname === '/', { timeout: 8000 });
      break;
    } catch {
      await page.waitForTimeout(15_000); // rate limiting de login
    }
  }
  await expect(page.getByTestId('total-por-cobrar-hoy')).toBeVisible();

  // Tablero
  await revisar(page, 'tablero', { foco: true });
  const filas = await page.getByTestId('cobro').count();
  resumen.push({ pantalla: 'tablero-cobros', filas });

  // Navegación (barra inferior / menú lateral)
  for (const id of ['nav-tablero', 'nav-clientes', 'nav-nuevo-prestamo', 'nav-configuracion']) {
    const el = page.getByTestId(id);
    if (!(await el.isVisible())) hallazgos.push({ pantalla: 'navegación', tipo: 'nav', detalle: `${id} no visible` });
  }

  // Clientes
  await page.goto('/clientes');
  await page.getByTestId('cliente-fila').first().waitFor();
  await revisar(page, 'clientes-lista', { foco: true });
  const hrefCliente = await page.getByTestId('cliente-enlace').first().getAttribute('href');
  await page.getByTestId('clientes-buscar').fill('zzzzzz-no-existe');
  await page.getByTestId('estado-vacio').waitFor({ timeout: 8000 }).catch(() => undefined);
  await revisar(page, 'clientes-vacio');
  await page.goto('/clientes/nuevo');
  await page.getByTestId('cliente-nombres').waitFor();
  await revisar(page, 'cliente-nuevo', { foco: true });
  await page.getByTestId('cliente-guardar').click();
  await revisar(page, 'cliente-nuevo-validacion');
  await page.goto(hrefCliente!);
  await page.getByTestId('cliente-titulo').waitFor();
  await revisar(page, 'cliente-detalle');
  await page.goto(`${hrefCliente}/editar`);
  await page.getByTestId('cliente-nombres').waitFor();
  await revisar(page, 'cliente-editar');

  // Préstamos: lista y localizar casos
  await page.goto('/prestamos');
  await page.getByTestId('prestamo-fila').first().waitFor();
  await revisar(page, 'prestamos-lista', { foco: true });
  const prestamos = await page.getByTestId('prestamo-fila').evaluateAll((rs) =>
    rs.map((r) => ({ texto: (r as HTMLElement).innerText, href: r.querySelector('a')?.getAttribute('href') ?? '' })),
  );
  const buscar = (re: RegExp) => prestamos.find((p) => re.test(p.texto))?.href;
  const diario = prestamos.find((p) => /Diario/.test(p.texto) && /Activo/.test(p.texto) && /Atraso/.test(p.texto))?.href ?? buscar(/Diario[\s\S]*Activo/);
  const libre = buscar(/Fecha libre[\s\S]*Activo/);
  const anulado = buscar(/Anulado/);
  const renovado = buscar(/Renovado/);
  const mensual = buscar(/Mensual[\s\S]*Activo/);

  // Préstamo nuevo con vista previa
  await page.goto('/prestamos/nuevo');
  await page.getByTestId('prestamo-buscar-cliente').waitFor();
  await revisar(page, 'prestamo-nuevo-vacio');
  await page.getByTestId('prestamo-buscar-cliente').fill('Ejemplo');
  await page.getByTestId('prestamo-opcion-cliente').first().waitFor();
  await page.getByTestId('prestamo-opcion-cliente').first().click();
  await page.getByTestId('prestamo-capital').fill('1000');
  await page.getByTestId('prestamo-tasa').click();
  await page.locator('mat-option').nth(1).click();
  await page.getByTestId('prestamo-cuotas').fill('30');
  await page.getByTestId('prestamo-previsualizar').click();
  await page.getByTestId('cronograma-vista').waitFor({ timeout: 10_000 });
  await revisar(page, 'prestamo-nuevo-vista-previa', { foco: true });

  // Detalle de préstamo
  if (diario) {
    await page.goto(diario);
    await page.getByTestId('prestamo-codigo').waitFor();
    await revisar(page, 'prestamo-detalle-diario');
    // Diálogo (anular)
    for (const [pantalla, boton] of [['dialogo-anular-pago', 'pago-anular'], ['dialogo-corregir-fecha', 'cuota-corregir-fecha']] as const) {
      const b = page.getByTestId(boton).first();
      if (!(await b.count())) continue;
      await b.click();
      await page.getByTestId('dialogo-confirmar').waitFor();
      await revisar(page, pantalla, { foco: true });
      await page.getByTestId('dialogo-cancelar').click();
    }
    // Pagar
    await page.goto(`${diario}/pagar`);
    await page.getByTestId('pago-monto').waitFor();
    await page.getByTestId('pago-monto').fill('50');
    await page.getByTestId('pago-aplicacion').waitFor({ timeout: 10_000 }).catch(() => undefined);
    await revisar(page, 'pagar-vista-previa', { foco: true });
    // Datepicker abierto
    const toggle = page.locator('mat-datepicker-toggle button').first();
    if (await toggle.count()) {
      await toggle.click();
      await page.locator('mat-calendar').waitFor({ timeout: 4000 }).catch(() => undefined);
      await revisar(page, 'pagar-calendario', { sinAxe: true });
      await page.keyboard.press('Escape');
    }
    await page.goto(`${diario}/renovar`);
    await page.getByTestId('renovacion-saldo').waitFor();
    await page.getByTestId('prestamo-capital').fill('2000');
    await page.getByTestId('prestamo-tasa').click();
    await page.locator('mat-option').nth(1).click();
    await page.getByTestId('prestamo-cuotas').fill('30');
    await page.getByTestId('renovacion-previsualizar').click();
    await page.getByTestId('renovacion-efectivo').waitFor({ timeout: 15_000 });
    await revisar(page, 'renovar-vista-previa');
  }
  if (libre) {
    await page.goto(libre);
    await page.getByTestId('prestamo-codigo').waitFor();
    await revisar(page, 'prestamo-detalle-fecha-libre');
    await page.goto(`${libre}/prorroga`);
    await page.getByTestId('prorroga-monto').waitFor({ timeout: 10_000 }).catch(() => undefined);
    await revisar(page, 'prorroga', { foco: true });
  }
  if (mensual) {
    await page.goto(mensual);
    await page.getByTestId('prestamo-codigo').waitFor();
    await revisar(page, 'prestamo-detalle-mensual');
  }
  for (const [pantalla, href] of [['anulado', anulado], ['renovado', renovado]] as const) {
    if (href) {
      await page.goto(href);
      await page.getByTestId('prestamo-codigo').waitFor();
      await revisar(page, `prestamo-detalle-${pantalla}`);
    }
  }

  // Configuración
  for (const [pantalla, ruta, espera] of [
    ['configuracion', '/configuracion', 'config-negocio'],
    ['config-mensajes', '/configuracion/mensajes', 'mensaje-VenceHoy'],
    ['config-contrato', '/configuracion/contrato', 'plantilla-contenido'],
    ['config-tokens', '/configuracion/tokens', 'token-nombre'],
  ] as const) {
    await page.goto(ruta);
    await page.getByTestId(espera).waitFor();
    await revisar(page, pantalla, { foco: pantalla === 'configuracion' });
  }

  // Estados: cargando y error
  await page.route('**/api/v1/tablero', async (r) => {
    await new Promise((res) => setTimeout(res, 2500));
    await r.continue().catch(() => undefined);
  });
  await page.goto('/clientes');
  await page.getByTestId('cliente-fila').first().waitFor();
  await page.getByTestId('nav-tablero').click();
  await page.getByTestId('estado-cargando').waitFor({ timeout: 3000 }).catch(() => hallazgos.push({ pantalla: 'tablero-cargando', tipo: 'estado', detalle: 'no se mostró estado de carga' }));
  if (QUIERE_CAPTURAS) await capturar(page, `${String(++n).padStart(2, '0')}-tablero-cargando`);
  await page.unroute('**/api/v1/tablero');
  await page.waitForTimeout(3000);
  await page.route('**/api/v1/prestamos?*', (r) => r.fulfill({ status: 500, contentType: 'application/problem+json', body: JSON.stringify({ title: 'Error del servidor', status: 500 }) }));
  await page.getByTestId('nav-clientes').click();
  await page.goto('/prestamos');
  await page.getByTestId('estado-error').waitFor({ timeout: 8000 }).catch(() => hallazgos.push({ pantalla: 'prestamos-error', tipo: 'estado', detalle: 'no se mostró estado de error' }));
  await revisar(page, 'prestamos-error');
  await page.unroute('**/api/v1/prestamos?*');

  // Cerrar sesión
  await page.goto('/configuracion');
  await page.getByTestId('cerrar-sesion').waitFor();
  await ctx.close();

  consola.forEach((c) => hallazgos.push({ pantalla: 'consola', tipo: 'consola', detalle: c }));

  guardar();
  const bloqueantes = hallazgos.filter((h) => !h.detalle.startsWith('(elipsis)') && h.tipo !== 'consola');
  console.log(`[${vp}] pantallas=${n} hallazgos=${bloqueantes.length}`);
  for (const h of bloqueantes.slice(0, 80)) console.log(`  ${h.pantalla} | ${h.tipo} | ${h.detalle}`);
  expect(bloqueantes, `hallazgos UX en ${vp}`).toEqual([]);
});
