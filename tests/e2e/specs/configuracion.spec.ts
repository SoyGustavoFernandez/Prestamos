import { expect, test, elegir } from '../support/fixtures';
import { dias } from '../support/fechas';
import { nuevoContexto } from '../support/api';

test.describe('HU-11 Configuración y plantillas de mensajes', () => {
  test('cambiar tasas, redondeo y datos del prestamista se conserva', async ({ page, cuenta }) => {
    await page.goto('/configuracion');
    await expect(page.getByTestId('config-tasa')).toHaveCount(3);
    await page.getByTestId('config-agregar-tasa').click();
    await page.getByTestId('config-tasa').last().fill('25');
    await elegir(page, 'config-redondeo', 'S/ 0.50');
    await page.getByTestId('config-prestamista-nombre').fill('Prestamista Ficticio');
    await page.getByTestId('config-prestamista-dni').fill('41234567');
    await page.getByTestId('config-guardar').click();
    await expect(page.locator('mat-snack-bar-container')).toContainText('Configuración guardada');
    await page.reload();
    await expect(page.getByTestId('config-tasa')).toHaveCount(4);
    const cfg = await cuenta.api.ok('get', '/configuracion');
    expect(cfg).toMatchObject({ tasasDisponibles: [0.1, 0.15, 0.2, 0.25], pasoRedondeo: 0.5, prestamistaDni: '41234567' });
  });

  test('editar y restaurar una plantilla de mensaje', async ({ page, cuenta }) => {
    expect(cuenta.token).toBeTruthy();
    await page.goto('/configuracion/mensajes');
    const campo = page.getByTestId('mensaje-VenceHoy');
    const guardado = async () =>
      (await cuenta.api.ok('get', '/plantillas-mensaje')).find((p: { tipo: string }) => p.tipo === 'VenceHoy').contenido;
    await expect(campo).toContainText('Nombre del cliente');
    await expect(campo).not.toContainText('{{');
    const original = await guardado();
    await campo.fill('Hola ');
    await page.getByTestId('mensaje-VenceHoy-insertar').click();
    await page.getByTestId('dato-Cliente.Nombre').click();
    await expect(page.getByRole('menu')).toHaveCount(0);
    await page.keyboard.type(', hoy vence su cuota');
    await expect(page.getByTestId('mensaje-ejemplo-VenceHoy')).toHaveText('Hola Juan Ejemplo Prueba, hoy vence su cuota');
    await page.getByTestId('mensaje-guardar-VenceHoy').click();
    await expect(page.locator('mat-snack-bar-container')).toContainText('Mensaje guardado');
    expect(await guardado()).toBe('Hola {{Cliente.Nombre}}, hoy vence su cuota');
    await page.reload();
    await expect(campo).toContainText('hoy vence su cuota');
    await page.getByTestId('mensaje-restaurar-VenceHoy').click();
    await expect(campo).toContainText('¡Gracias!');
    expect(await guardado()).toBe(original);
  });
});

test.describe('HU-13 Token de API', () => {
  test('crear un token (se muestra una vez), consultar el resumen diario y revocarlo', async ({ page, cuenta }) => {
    const { api } = cuenta;
    const c = await api.cliente();
    await api.prestamo(c.id, { capital: 100, numeroCuotas: 2, fechaEntrega: dias(-1) });

    await page.goto('/configuracion/tokens');
    await page.getByTestId('token-nombre').fill('Resumen externo');
    await page.getByTestId('token-crear').click();
    await expect(page.getByTestId('token-valor')).toHaveText(/^pst_/);
    const token = (await page.getByTestId('token-valor').innerText()).trim();
    await expect(page.getByTestId('token-fila')).toContainText('Vigente');

    const externo = await nuevoContexto();
    const pedir = () => externo.get('/api/v1/resumen-diario?dias=3', { headers: { Authorization: `Bearer ${token}` } });
    const r = await pedir();
    expect(r.status()).toBe(200);
    expect((await r.json()).prestamosActivos).toHaveLength(1);

    await page.reload();
    await expect(page.getByTestId('token-fila')).toBeVisible();
    await expect(page.getByTestId('token-valor')).toHaveCount(0);
    await page.getByTestId('token-revocar').click();
    await page.getByTestId('dialogo-confirmar').click();
    await expect(page.getByTestId('token-fila')).toContainText('Revocado');
    expect((await pedir()).status()).toBe(401);
    await externo.dispose();
  });
});
