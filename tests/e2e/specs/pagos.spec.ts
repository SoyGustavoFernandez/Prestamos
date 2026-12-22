import { expect, test, elegir } from '../support/fixtures';
import { corta, dias, hoy } from '../support/fechas';

test.describe('HU-04 Registrar pago', () => {
  test('caso 7: cuota de S/ 549 pagada en dos partes (500 + 49) pasa de Parcial a Pagada', async ({ page, cuenta }) => {
    const { api } = cuenta;
    const c = await api.cliente();
    const p = await api.prestamo(c.id, { capital: 1098, numeroCuotas: 2, fechaEntrega: dias(0) });

    await page.goto(`/prestamos/${p.id}`);
    await page.getByTestId('accion-pagar').click();
    await expect(page.getByTestId('pago-monto')).toHaveValue('549.00');
    await page.getByTestId('pago-monto').fill('500');
    await expect(page.getByTestId('pago-saldo-despues')).toContainText('S/ 598.00');
    await expect(page.getByTestId('pago-aplicacion')).toContainText('Parcial');
    await elegir(page, 'pago-medio', 'Yape');
    await page.getByTestId('pago-nota').fill('Primera parte');
    await page.getByTestId('pago-confirmar').click();

    await expect(page).toHaveURL(new RegExp(`/prestamos/${p.id}$`));
    const primera = page.getByTestId('cuota-fila').first();
    await expect(primera.getByTestId('cuota-estado')).toContainText('Parcial');
    await expect(primera.getByTestId('cuota-saldo')).toContainText('S/ 49.00');
    await expect(page.getByTestId('pago-fila')).toContainText('Yape');

    await page.getByTestId('accion-pagar').click();
    await expect(page.getByTestId('pago-monto')).toHaveValue('49.00');
    await page.getByTestId('pago-confirmar').click();
    await expect(primera.getByTestId('cuota-estado')).toContainText('Pagada');
    await expect(page.getByTestId('resumen-saldo')).toContainText('S/ 549.00');
    await expect(page.getByTestId('pago-fila')).toHaveCount(2);
  });

  test('caso 8: pago adelantado 3 días antes del vencimiento', async ({ page, cuenta }) => {
    const { api } = cuenta;
    const c = await api.cliente();
    const p = await api.prestamo(c.id, { capital: 100, modalidad: 'FechaLibre', numeroCuotas: 1, fechaEntrega: dias(-2), fechaPrimeraCuota: dias(3) });

    await page.goto(`/prestamos/${p.id}/pagar`);
    await expect(page.getByTestId('pago-monto')).toHaveValue('100.00');
    await page.getByTestId('pago-confirmar').click();
    await expect(page.getByTestId('prestamo-estado')).toContainText('Cancelado');
    await expect(page.getByTestId('accion-pagar')).toHaveCount(0);
    const d = await api.detalle(p.id);
    expect(d.cuotas[0]).toMatchObject({ estado: 'Pagada', fechaPagoCompleto: hoy(), vencida: false });
    await expect(page.getByTestId('pago-fila')).toContainText(corta(hoy()));
  });

  test('caso 9: el excedente cubre las 3 cuotas más antiguas; no se puede pagar más que el saldo', async ({ page, cuenta }) => {
    const { api } = cuenta;
    const c = await api.cliente();
    const p = await api.prestamo(c.id, { capital: 300, numeroCuotas: 10, fechaEntrega: dias(-5) });

    await page.goto(`/prestamos/${p.id}/pagar`);
    await page.getByTestId('pago-monto').fill('301');
    await expect(page.locator('app-aviso')).toContainText(/saldo/i);
    await expect(page.getByTestId('pago-confirmar')).toBeDisabled();

    await page.getByTestId('pago-monto').fill('90');
    await expect(page.getByTestId('pago-aplicacion')).toHaveCount(3);
    await page.getByTestId('pago-confirmar').click();
    await expect(page).toHaveURL(new RegExp(`/prestamos/${p.id}$`));
    const d = await api.detalle(p.id);
    expect(d.cuotas.slice(0, 4).map((x: { estado: string }) => x.estado)).toEqual(['Pagada', 'Pagada', 'Pagada', 'Pendiente']);
    expect(d.saldoPendiente).toBe(210);
  });
});

test.describe('HU-05 Anular pago', () => {
  test('exige motivo, revierte la aplicación y conserva el pago en el historial', async ({ page, cuenta }) => {
    const { api } = cuenta;
    const c = await api.cliente();
    const p = await api.prestamo(c.id, { capital: 300, numeroCuotas: 10, fechaEntrega: dias(-1) });
    await api.pagar(p, 60);

    await page.goto(`/prestamos/${p.id}`);
    await expect(page.getByTestId('resumen-saldo')).toContainText('S/ 240.00');
    await page.getByTestId('pago-anular').click();
    await page.getByTestId('dialogo-confirmar').click();
    await expect(page.getByText('Este campo es obligatorio.')).toBeVisible();
    await page.getByTestId('dialogo-motivo').fill('Monto mal digitado');
    await page.getByTestId('dialogo-confirmar').click();

    await expect(page.getByTestId('resumen-saldo')).toContainText('S/ 300.00');
    await expect(page.getByTestId('pago-fila')).toHaveCount(1);
    await expect(page.getByTestId('pago-fila')).toContainText('Monto mal digitado');
    await expect(page.getByTestId('pago-anular')).toHaveCount(0);
    for (const f of await page.getByTestId('cuota-estado').all()) await expect(f).toContainText('Pendiente');
  });
});
