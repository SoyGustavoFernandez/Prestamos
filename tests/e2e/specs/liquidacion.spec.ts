import { expect, test, elegir, texto } from '../support/fixtures';
import { dias } from '../support/fechas';

// Entrega hace 45 días: la primera cuota ya venció y la segunda es la del mes en curso.
const alFinal = () => ({
  capital: 100,
  tipoInteres: 'Tasa',
  tasaInteres: 0.2,
  modalidad: 'Mensual',
  reglaMensual: 'DiaFijo',
  diaPagoMensual: Number(dias(-45).slice(8, 10)),
  numeroCuotas: 3,
  formaPagoCapital: 'AlFinal',
  fechaEntrega: dias(-45),
});

test.describe('RN-15 Pagar todo hoy y correr el capital', () => {
  test('perdona los meses que faltan y se puede anular', async ({ page, cuenta }) => {
    const { api } = cuenta;
    const p = await api.prestamo((await api.cliente()).id, alFinal());

    await page.goto(`/prestamos/${p.id}`);
    await page.getByTestId('accion-liquidar').click();
    await expect(page.getByTestId('liquidacion-monto')).toContainText('S/ 140.00');
    await expect(page.getByTestId('liquidacion-perdonado')).toContainText('S/ 20.00');

    await elegir(page, 'liquidacion-calculo', 'Solo los días que pasaron');
    await expect(page.getByTestId('liquidacion-dias')).toBeVisible();
    await expect(page.getByTestId('liquidacion-monto')).not.toContainText('S/ 140.00');
    await elegir(page, 'liquidacion-calculo', 'El mes completo');
    await expect(page.getByTestId('liquidacion-monto')).toContainText('S/ 140.00');

    await page.getByTestId('liquidacion-confirmar').click();
    await expect(page.getByTestId('prestamo-estado')).toContainText('Cancelado');
    await expect(page.getByTestId('resumen-interes-perdonado')).toContainText('S/ 20.00');
    await expect(page.getByTestId('cuota-perdonado')).toHaveCount(1);
    expect(await texto(page.getByTestId('pago-fila').first())).toContain('Pago total anticipado');

    await page.getByTestId('pago-anular').click();
    await page.getByTestId('dialogo-motivo').fill('Error de registro');
    await page.getByTestId('dialogo-confirmar').click();
    await expect(page.getByTestId('prestamo-estado')).toContainText('Activo');
    await expect(page.getByTestId('resumen-saldo')).toContainText('S/ 160.00');
    await expect(page.getByTestId('cuota-perdonado')).toHaveCount(0);
  });

  test('cuando solo falta la última cuota se paga el interés y el capital pasa al mes siguiente', async ({ page, cuenta }) => {
    const { api } = cuenta;
    const p = await api.prestamo((await api.cliente()).id, alFinal());
    await api.pagar(p, 40);

    await page.goto(`/prestamos/${p.id}`);
    await page.getByTestId('accion-prorroga').click();
    await expect(page.getByTestId('prorroga-monto')).toContainText('S/ 20.00');
    await expect(page.getByTestId('prorroga-nueva-cuota')).toContainText('S/ 120.00');
    await page.getByTestId('prorroga-confirmar').click();

    await expect(page.getByTestId('prestamo-estado')).toContainText('Prorrogado');
    await expect(page.getByTestId('cuota-fila')).toHaveCount(4);
    await expect(page.getByTestId('accion-prorroga')).toBeVisible();
    await expect(page.getByTestId('accion-liquidar')).toBeVisible();
  });
});
