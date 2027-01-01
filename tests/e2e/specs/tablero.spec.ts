import { expect, test } from '../support/fixtures';
import { dias, hoy } from '../support/fechas';
import { unico } from '../support/api';

test.describe('HU-01 Tablero diario', () => {
  test('tenant nuevo: totales en cero y secciones vacías', async ({ page, cuenta }) => {
    await page.goto('/');
    await expect(page.getByTestId('total-por-cobrar-hoy')).toContainText('S/ 0.00');
    await expect(page.getByTestId('total-vencido')).toContainText('S/ 0.00');
    await expect(page.getByTestId('total-cobrado-hoy')).toContainText('S/ 0.00');
    await expect(page.getByTestId('total-capital-calle')).toContainText('S/ 0.00');
    for (const s of ['vencidos', 'hoy', 'proximos']) {
      await expect(page.getByTestId(`seccion-${s}`).getByTestId('estado-vacio')).toBeVisible();
    }
    expect(cuenta.token).toBeTruthy();
  });

  test('secciones, orden por atraso, totales, pago desde el tablero y WhatsApp', async ({ page, cuenta, context }) => {
    const { api } = cuenta;
    const s = unico();
    const v1 = await api.cliente({ nombres: `Diaria${s}`, apellidos: 'Cobrar' });
    const v2 = await api.cliente({ nombres: `Libre${s}`, apellidos: 'Atrasada' });
    // Diario de 10 cuotas de S/ 30, entregado hace 5 días: 4 vencidas, 1 hoy, 5 próximas.
    const p1 = await api.prestamo(v1.id, { capital: 300, numeroCuotas: 10, modalidad: 'Diario', fechaEntrega: dias(-5) });
    // Fecha libre S/ 500 vencida hace 20 días.
    const p2 = await api.prestamo(v2.id, { capital: 500, modalidad: 'FechaLibre', numeroCuotas: 1, fechaEntrega: dias(-30), fechaPrimeraCuota: dias(-20) });

    await page.goto('/');
    await expect(page.getByTestId('total-por-cobrar-hoy')).toContainText('S/ 30.00');
    await expect(page.getByTestId('total-vencido')).toContainText('S/ 620.00'); // 4 × 30 + 500
    await expect(page.getByTestId('total-cobrado-hoy')).toContainText('S/ 0.00');
    await expect(page.getByTestId('total-capital-calle')).toContainText('S/ 800.00');

    const vencidos = page.getByTestId('seccion-vencidos').getByTestId('cobro');
    await expect(vencidos).toHaveCount(5);
    await expect(page.getByTestId('seccion-hoy').getByTestId('cobro')).toHaveCount(1);
    await expect(page.getByTestId('seccion-proximos').getByTestId('cobro')).toHaveCount(5);

    // Más días de atraso primero: la cuota de fecha libre (20 días) va antes que las diarias.
    await expect(vencidos.first().getByTestId('cobro-cliente')).toContainText(`Libre${s}`);
    await expect(vencidos.first()).toContainText('20');
    await expect(vencidos.first().getByTestId('cobro-saldo')).toContainText('S/ 500.00');
    await expect(vencidos.last().getByTestId('cobro-cliente')).toContainText(`Diaria${s}`);
    // La fila muestra el número de cuota sobre el total
    await expect(page.getByTestId('seccion-hoy').getByTestId('cobro')).toContainText('5/10');

    // HU-09 desde el tablero: WhatsApp abre una pestaña con el mensaje listo
    await context.route('https://wa.me/**', (r) => r.fulfill({ status: 200, contentType: 'text/html', body: '<html><body>wa</body></html>' }));
    const respuesta = page.waitForResponse((r) => r.url().includes('/recordatorio') && r.request().method() === 'POST');
    const popup = page.waitForEvent('popup');
    await vencidos.first().getByTestId('whatsapp').click();
    const wa = await popup;
    const cuerpo = await (await respuesta).json();
    expect(cuerpo.tipo).toBe('Vencido');
    expect(cuerpo.url).toMatch(/^https:\/\/wa\.me\/51\d{9}\?text=/);
    expect(cuerpo.mensaje).toContain(`Libre${s}`);
    await wa.waitForURL(/https:\/\/wa\.me\/51\d{9}\?text=/);
    expect(decodeURIComponent(new URL(wa.url()).searchParams.get('text') ?? '')).toBe(cuerpo.mensaje);
    await wa.close();
    const detalle2 = await api.detalle(p2.id);
    expect(detalle2.eventos.some((e: { tipo: string }) => e.tipo === 'RecordatorioAbierto')).toBeTruthy();

    // HU-04 desde el tablero: pagar la cuota de hoy (monto sugerido = su saldo)
    await page.getByTestId('seccion-hoy').getByTestId('cobro-pagar').click();
    await expect(page).toHaveURL(/\/prestamos\/.+\/pagar\?volver=tablero/);
    await expect(page.getByTestId('pago-monto')).toHaveValue('30.00');
    await expect(page.getByTestId('pago-aplicacion')).toHaveCount(1);
    await page.getByTestId('pago-confirmar').click();
    await expect(page).toHaveURL(/\/$/);
    await expect(page.getByTestId('total-cobrado-hoy')).toContainText('S/ 30.00');
    // Cuota de hoy cobrada (la cuota más antigua pendiente es una vencida: el pago se aplica a la más antigua)
    const d1 = await api.detalle(p1.id);
    expect(d1.totalPagado).toBe(30);
  });

  test('"Cobrado hoy" suma solo pagos de hoy y no cuenta los anulados', async ({ page, cuenta }) => {
    const { api } = cuenta;
    const c = await api.cliente();
    const p = await api.prestamo(c.id, { capital: 300, numeroCuotas: 10, fechaEntrega: dias(-5) });
    const pago = await api.pagar(p, 60, { fechaPago: hoy() });
    await page.goto('/');
    await expect(page.getByTestId('total-cobrado-hoy')).toContainText('S/ 60.00');
    await api.ok('post', `/prestamos/${p.id}/pagos/${pago.pago.id}/anular`, { motivo: 'Error de digitación', version: pago.prestamo.version });
    await page.reload();
    await expect(page.getByTestId('total-cobrado-hoy')).toContainText('S/ 0.00');
    const largo = new Intl.DateTimeFormat('es-PE', { day: 'numeric', month: 'long', timeZone: 'UTC' });
    await expect(page.getByTestId('tablero-fecha')).toContainText(largo.format(new Date(`${hoy()}T00:00:00Z`)));
  });
});
