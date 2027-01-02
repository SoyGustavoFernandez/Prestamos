import { readFileSync } from 'node:fs';
import { expect, test } from '../support/fixtures';
import { dias } from '../support/fechas';

// PNG de 1×1 válido (el servidor verifica los magic bytes).
const PNG = Buffer.from('iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg==', 'base64');

test.describe('HU-10 Contrato', () => {
  test('editar la plantilla, generar el PDF, adjuntar el firmado y descargarlos', async ({ page, cuenta }) => {
    const { api } = cuenta;
    const c = await api.cliente({ dni: '45871236' });
    const p = await api.prestamo(c.id, { capital: 100, numeroCuotas: 2, fechaEntrega: dias(0) });

    await page.goto('/configuracion/contrato');
    await expect(page.getByTestId('contrato-version')).toContainText('Versión 1');
    await page.getByTestId('plantilla-contenido').fill('# Contrato {{Marcador.Inventado}}');
    await page.getByTestId('plantilla-guardar').click();
    await expect(page.locator('app-aviso')).toContainText('no existe');
    await page.getByTestId('plantilla-contenido').fill('Contrato');
    await page.getByTestId('plantilla-contenido-estilo').click();
    await page.getByRole('menuitem', { name: 'Título principal' }).click();
    await expect(page.getByRole('menu')).toHaveCount(0);
    await page.keyboard.press('Enter');
    await page.getByTestId('plantilla-contenido-insertar').click();
    await page.getByTestId('dato-Cliente.Nombre').click();
    await expect(page.getByRole('menu')).toHaveCount(0);
    await page.keyboard.type(' debe ');
    await page.getByTestId('plantilla-contenido-insertar').click();
    await page.getByTestId('dato-Prestamo.Total').click();
    await expect(page.getByRole('menu')).toHaveCount(0);
    await page.getByTestId('plantilla-contenido-insertar').click();
    await page.getByTestId('dato-Cronograma').click();
    await expect(page.getByRole('menu')).toHaveCount(0);
    await page.getByTestId('plantilla-guardar').click();
    await expect(page.getByTestId('contrato-version')).toContainText('Versión 2');
    expect((await api.ok('get', '/plantilla-contrato')).contenido).toBe(
      '# Contrato\n\n{{Cliente.Nombre}} debe {{Prestamo.Total}}\n\n{{Cronograma}}',
    );
    const vista = page.waitForEvent('download');
    await page.getByTestId('plantilla-vista-previa').click();
    expect(readFileSync(await (await vista).path()).subarray(0, 4).toString()).toBe('%PDF');

    await page.goto(`/prestamos/${p.id}`);
    await expect(page.getByTestId('contrato-estado')).toContainText('Sin PDF generado');
    await page.getByTestId('contrato-generar').click();
    await expect(page.getByTestId('contrato-estado')).toContainText('PDF generado');
    const pdf = page.waitForEvent('download');
    await page.getByTestId('contrato-descargar').click();
    const bajado = await pdf;
    expect(bajado.suggestedFilename()).toBe(`contrato-${p.codigo}.pdf`);
    expect(readFileSync(await bajado.path()).subarray(0, 4).toString()).toBe('%PDF');

    await page.getByTestId('contrato-archivo').setInputFiles({ name: 'falso.pdf', mimeType: 'application/pdf', buffer: Buffer.from('no soy un pdf') });
    await expect(page.locator('mat-snack-bar-container').filter({ hasText: /PDF|tipo|permit/i })).toBeVisible();
    await expect(page.getByTestId('contrato-estado')).toContainText('Sin contrato firmado');

    await page.getByTestId('contrato-archivo').setInputFiles({ name: 'firmado.png', mimeType: 'image/png', buffer: PNG });
    await expect(page.getByTestId('contrato-estado')).toContainText('Firmado adjuntado');
    const firmado = page.waitForEvent('download');
    await page.getByTestId('contrato-descargar-firmado').click();
    const f = await firmado;
    expect(f.suggestedFilename()).toBe(`contrato-firmado-${p.codigo}.png`);
    expect(readFileSync(await f.path()).equals(PNG)).toBeTruthy();
  });
});
