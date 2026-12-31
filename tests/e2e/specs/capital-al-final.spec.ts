import { expect, test, texto } from '../support/fixtures';
import { unico } from '../support/api';
import { llenarCondiciones } from '../support/ui';

test.describe('RN-15 Solo interés cada mes y capital al final', () => {
  test('S/ 100 al 20 % mensual a 3 meses → 20, 20 y 120; se guarda, se cobra y se renueva', async ({ page, cuenta }) => {
    const { api } = cuenta;
    const s = unico();
    const c = await api.cliente({ nombres: `Interes${s}`, apellidos: 'Al Final' });
    await page.goto('/prestamos/nuevo');
    await page.getByTestId('prestamo-buscar-cliente').fill(`Interes${s}`);
    await page.getByTestId('prestamo-opcion-cliente').filter({ hasText: `Interes${s}` }).click();

    // En diario no se ofrece
    await expect(page.getByTestId('prestamo-forma-capital')).toHaveCount(0);
    await llenarCondiciones(page, { capital: '100', tasa: '20 %', modalidad: 'Mensual', cuotas: 3, regla: 'Un día fijo del mes', diaPago: 15, capitalAlFinal: true });
    await expect(page.getByTestId('prestamo-forma-capital-ayuda')).toBeVisible();

    await page.getByTestId('prestamo-previsualizar').click();
    await expect(page.getByTestId('previa-total')).toContainText('S/ 160.00');
    await expect(page.getByTestId('previa-interes')).toContainText('S/ 60.00');
    await expect(page.getByTestId('previa-cuota')).toContainText('S/ 20.00');
    await expect(page.getByTestId('previa-ultima-cuota')).toContainText('S/ 120.00');
    await expect(page.getByTestId('previa-fila')).toHaveCount(3);

    await page.getByTestId('prestamo-guardar').click();
    await expect(page).toHaveURL(/\/prestamos\/[0-9a-f-]{36}$/);
    await expect(page.getByTestId('resumen-forma-capital')).toContainText('capital al final');
    expect(await texto(page.getByTestId('resumen-interes'))).toContain('20 % mensual');
    await expect(page.getByTestId('cuota-saldo')).toHaveText([/20\.00/, /20\.00/, /120\.00/]);
    await expect(page.getByTestId('accion-prorroga')).toHaveCount(0);

    const lista = await api.ok('get', `/prestamos?clienteId=${c.id}`);
    await api.pagar(await api.detalle(lista.items[0].id), 20);
    await page.reload();
    await expect(page.getByTestId('resumen-saldo')).toContainText('S/ 140.00');

    await page.getByTestId('accion-renovar').click();
    await llenarCondiciones(page, { capital: '200', tasa: '20 %', modalidad: 'Mensual', cuotas: 2, regla: 'A fin de mes', capitalAlFinal: true });
    await page.getByTestId('renovacion-previsualizar').click();
    await expect(page.getByTestId('renovacion-efectivo')).toContainText('S/ 60.00');
    await expect(page.getByTestId('previa-ultima-cuota')).toContainText('S/ 240.00');
    await page.getByTestId('renovacion-confirmar').click();
    await expect(page.getByTestId('prestamo-origen')).toBeVisible();
    await expect(page.getByTestId('resumen-total')).toContainText('S/ 280.00');
    await expect(page.getByTestId('resumen-forma-capital')).toBeVisible();
  });
});
