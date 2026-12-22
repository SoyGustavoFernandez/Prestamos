import { expect, test, fecha } from '../support/fixtures';
import { corta, dias } from '../support/fechas';

test.describe('HU-12 Corregir fecha de una cuota', () => {
  test('exige motivo y deja constancia en el historial', async ({ page, cuenta }) => {
    const { api } = cuenta;
    const c = await api.cliente();
    const p = await api.prestamo(c.id, { capital: 100, numeroCuotas: 2, fechaEntrega: dias(0) });

    await page.goto(`/prestamos/${p.id}`);
    await page.getByTestId('cuota-corregir-fecha').first().click();
    await fecha(page, 'dialogo-fecha', corta(dias(9)));
    await page.getByTestId('dialogo-confirmar').click();
    await expect(page.getByText('Este campo es obligatorio.')).toBeVisible();
    await page.getByTestId('dialogo-motivo').fill('Se digitó mal la fecha');
    await page.getByTestId('dialogo-confirmar').click();

    await expect(page.getByTestId('cuota-fecha').first()).toContainText(corta(dias(9)));
    await expect(page.getByTestId('eventos')).toContainText(/fecha/i);
    const cuota = (await api.detalle(p.id)).cuotas[0];
    expect([cuota.fechaVencimiento, cuota.fechaVencimientoOriginal]).toEqual([dias(9), dias(1)]);
  });
});

test.describe('HU-09 Recordatorio por WhatsApp desde el préstamo', () => {
  for (const [tipo, entrega] of [['Vencido', -10], ['VenceHoy', -1], ['ProximoAVencer', 0]] as const) {
    test(`abre wa.me con la plantilla ${tipo} y registra el evento`, async ({ page, cuenta, context }) => {
      const { api } = cuenta;
      const c = await api.cliente({ telefono: '987654321' });
      const p = await api.prestamo(c.id, { capital: 50, numeroCuotas: 1, fechaEntrega: dias(entrega) });
      await context.route('https://wa.me/**', (r) => r.fulfill({ status: 200, contentType: 'text/html', body: 'wa' }));

      await page.goto(`/prestamos/${p.id}`);
      const respuesta = page.waitForResponse((r) => r.url().includes('/recordatorio'));
      const ventana = page.waitForEvent('popup');
      await page.getByTestId('whatsapp').click();
      const wa = await ventana;
      const cuerpo = await (await respuesta).json();
      await wa.waitForURL(/https:\/\/wa\.me\/51987654321\?text=/);
      expect(cuerpo.tipo).toBe(tipo);
      expect(decodeURIComponent(new URL(wa.url()).searchParams.get('text')!)).toBe(cuerpo.mensaje);
      expect(cuerpo.mensaje).not.toContain('{{');
      await wa.close();
      await expect(page.getByTestId('eventos')).toContainText(/recordatorio/i);
    });
  }
});
