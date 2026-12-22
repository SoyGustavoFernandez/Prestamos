import { expect, test, fecha } from '../support/fixtures';
import { corta, dias } from '../support/fechas';

/** `yyyy-MM-dd` + 1 mes (fin de mes ajustado), como RN-08. */
function masUnMes(iso: string): string {
  const [a, m, d] = iso.split('-').map(Number);
  const ultimo = new Date(Date.UTC(a, m + 1, 0)).getUTCDate();
  return new Date(Date.UTC(a, m, Math.min(d, ultimo))).toISOString().slice(0, 10);
}

test.describe('HU-06 Pagar solo interés (prórroga)', () => {
  test('caso 10: fecha libre S/ 600 sin interés se corre un mes', async ({ page, cuenta }) => {
    const { api } = cuenta;
    const c = await api.cliente();
    const vence = dias(5);
    const p = await api.prestamo(c.id, { capital: 600, modalidad: 'FechaLibre', numeroCuotas: 1, fechaEntrega: dias(-10), fechaPrimeraCuota: vence });

    await page.goto(`/prestamos/${p.id}`);
    await page.getByTestId('accion-prorroga').click();
    await expect(page.getByTestId('prorroga-monto')).toContainText('S/ 0.00');
    await expect(page.getByTestId('prorroga-nueva-fecha')).toContainText(corta(masUnMes(vence)));
    await expect(page.getByTestId('prorroga-nueva-cuota')).toContainText('S/ 600.00');
    await page.getByTestId('prorroga-confirmar').click();

    await expect(page.getByTestId('prestamo-estado')).toContainText('Prorrogado');
    await expect(page.getByTestId('resumen-prorrogas')).toContainText('1');
    await expect(page.getByTestId('cuota-fila')).toHaveCount(2);
    await expect(page.getByTestId('resumen-saldo')).toContainText('S/ 600.00');
  });

  test('caso 11: S/ 1,000 al 15 % paga 150, luego 1,150 y queda Cancelado con S/ 300 de interés', async ({ page, cuenta }) => {
    const { api } = cuenta;
    const c = await api.cliente();
    const p = await api.prestamo(c.id, {
      capital: 1000, tipoInteres: 'Tasa', tasaInteres: 0.15, modalidad: 'FechaLibre', numeroCuotas: 1,
      fechaEntrega: dias(-20), fechaPrimeraCuota: dias(10),
    });

    await page.goto(`/prestamos/${p.id}/prorroga`);
    await expect(page.getByTestId('prorroga-monto')).toContainText('S/ 150.00');
    await fecha(page, 'prorroga-fecha-vencimiento', corta(dias(45)));
    await expect(page.getByTestId('prorroga-nueva-fecha')).toContainText(corta(dias(45)));
    await page.getByTestId('prorroga-confirmar').click();
    await expect(page.getByTestId('prestamo-estado')).toContainText('Prorrogado');
    await expect(page.getByTestId('resumen-saldo')).toContainText('S/ 1,150.00');

    await page.getByTestId('accion-pagar').click();
    await expect(page.getByTestId('pago-monto')).toHaveValue('1150.00');
    await page.getByTestId('pago-confirmar').click();
    await expect(page.getByTestId('prestamo-estado')).toContainText('Cancelado');
    await expect(page.getByTestId('resumen-interes-cobrado')).toContainText('S/ 300.00');
  });

  test('anular el pago de solo interés deshace la prórroga; no se ofrece en préstamos de varias cuotas', async ({ page, cuenta }) => {
    const { api } = cuenta;
    const c = await api.cliente();
    const varias = await api.prestamo(c.id, { capital: 100, numeroCuotas: 2, fechaEntrega: dias(0) });
    await page.goto(`/prestamos/${varias.id}`);
    await expect(page.getByTestId('accion-pagar')).toBeVisible();
    await expect(page.getByTestId('accion-prorroga')).toHaveCount(0);

    const p = await api.prestamo(c.id, {
      capital: 200, tipoInteres: 'Tasa', tasaInteres: 0.1, modalidad: 'FechaLibre', numeroCuotas: 1,
      fechaEntrega: dias(-1), fechaPrimeraCuota: dias(10),
    });
    await page.goto(`/prestamos/${p.id}/prorroga`);
    await page.getByTestId('prorroga-confirmar').click();
    await expect(page.getByTestId('cuota-fila')).toHaveCount(2);
    await page.getByTestId('pago-anular').click();
    await page.getByTestId('dialogo-motivo').fill('Prórroga registrada por error');
    await page.getByTestId('dialogo-confirmar').click();
    await expect(page.getByTestId('prestamo-estado')).toContainText('Activo');
    await expect(page.getByTestId('resumen-prorrogas')).toContainText('0');
    await expect(page.getByTestId('cuota-estado').first()).toContainText('Pendiente');
    await expect(page.getByTestId('cuota-estado').last()).toContainText('Anulada');
  });
});
