import { expect, test } from '../support/fixtures';
import { dias } from '../support/fechas';
import { llenarCondiciones } from '../support/ui';

test.describe('HU-07 Renovar préstamo', () => {
  test('caso 12: pendiente S/ 600, nuevo S/ 1,000 → entrega S/ 400; anterior Renovado; anular el nuevo lo revierte', async ({ page, cuenta }) => {
    const { api } = cuenta;
    const c = await api.cliente();
    const p = await api.prestamo(c.id, { capital: 1000, numeroCuotas: 10, fechaEntrega: dias(-4) });
    await api.pagar(p, 400);

    await page.goto(`/prestamos/${p.id}`);
    await page.getByTestId('accion-renovar').click();
    await expect(page.getByTestId('renovacion-saldo')).toContainText('S/ 600.00');
    await llenarCondiciones(page, { capital: '1000', sinInteres: true, cuotas: 10 });
    await page.getByTestId('renovacion-previsualizar').click();
    await expect(page.getByTestId('renovacion-descuento')).toContainText('S/ 600.00');
    await expect(page.getByTestId('renovacion-efectivo')).toContainText('S/ 400.00');
    await page.getByTestId('renovacion-confirmar').click();

    await expect(page.getByTestId('prestamo-origen')).toBeVisible();
    await expect(page.getByTestId('prestamo-estado')).toContainText('Activo');
    const nuevoUrl = page.url();
    await page.getByTestId('prestamo-origen').click();
    await expect(page.getByTestId('prestamo-estado')).toContainText('Renovado');
    await expect(page.getByTestId('pago-fila').first()).toContainText('Liquidación por renovación');
    await expect(page.getByTestId('pago-anular')).toHaveCount(0);
    await expect(page.getByTestId('accion-pagar')).toHaveCount(0);

    // Anular el préstamo nuevo (sin pagos) revierte la liquidación y reactiva el anterior.
    await page.goto(nuevoUrl);
    await page.getByTestId('accion-anular').click();
    await page.getByTestId('dialogo-motivo').fill('Renovación por error');
    await page.getByTestId('dialogo-confirmar').click();
    await expect(page.getByTestId('prestamo-estado')).toContainText('Anulado');
    const d = await api.detalle(p.id);
    expect([d.estado, d.saldoPendiente]).toEqual(['Activo', 600]);
  });

  test('caso 13: pendiente S/ 1,200 y capital nuevo S/ 1,000 queda bloqueado', async ({ page, cuenta }) => {
    const { api } = cuenta;
    const c = await api.cliente();
    const p = await api.prestamo(c.id, { capital: 1200, numeroCuotas: 12, fechaEntrega: dias(0) });

    await page.goto(`/prestamos/${p.id}/renovar`);
    await llenarCondiciones(page, { capital: '1000', sinInteres: true, cuotas: 10 });
    await page.getByTestId('renovacion-previsualizar').click();
    await expect(page.locator('app-aviso')).toContainText('S/ 1,200.00');
    await expect(page.getByTestId('renovacion-confirmar')).toHaveCount(0);
    expect((await api.detalle(p.id)).estado).toBe('Activo');
  });
});
