import { randomUUID } from 'node:crypto';
import { expect, test } from '../support/fixtures';
import { dias } from '../support/fechas';
import { nuevoContexto, registrar } from '../support/api';

test.describe('Caso 15: aislamiento entre tenants', () => {
  test('el tenant A no lee ni modifica por ID datos del tenant B (API y pantalla)', async ({ page, cuenta }) => {
    const ctx = await nuevoContexto();
    const b = await registrar(ctx);
    const c = await b.api.cliente();
    const p = await b.api.prestamo(c.id, { capital: 100, numeroCuotas: 2, fechaEntrega: dias(0) });

    const intentos: ['get' | 'post', string, unknown?][] = [
      ['get', `/prestamos/${p.id}`],
      ['get', `/clientes/${c.id}`],
      ['post', `/prestamos/${p.id}/anular`, { motivo: 'intruso', version: p.version }],
      ['post', `/prestamos/${p.id}/pagos`, { idempotencyKey: randomUUID(), version: p.version, monto: 1, fechaPago: dias(0), medio: 'Efectivo' }],
      ['get', `/prestamos/${p.id}/contrato/pdf`],
    ];
    for (const [metodo, ruta, cuerpo] of intentos) {
      const r = await cuenta.api.crudo(metodo, ruta, cuerpo);
      expect(r.status(), `${metodo} ${ruta}`).toBe(404);
    }

    await page.goto(`/prestamos/${p.id}`);
    await expect(page.getByTestId('estado-error')).toBeVisible();
    await expect(page.getByTestId('prestamo-codigo')).toHaveCount(0);
    await page.goto(`/clientes/${c.id}`);
    await expect(page.getByTestId('estado-error')).toBeVisible();
    expect((await b.api.detalle(p.id)).estado).toBe('Activo');
    await ctx.dispose();
  });
});
