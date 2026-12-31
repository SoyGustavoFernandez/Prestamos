import { expect, test, elegir, texto } from '../support/fixtures';
import { dias, hoy } from '../support/fechas';
import { unico } from '../support/api';
import { llenarCondiciones } from '../support/ui';

test.describe('HU-03 Crear préstamo con vista previa', () => {
  test('caso 1: diario 30 cuotas, S/ 1,000 al 15 %, redondeo 0.01 → 29 × 38.34 + 38.14; se guarda igual que la vista previa', async ({ page, cuenta }) => {
    const s = unico();
    const c = await cuenta.api.cliente({ nombres: `Cliente${s}`, apellidos: 'Diario' });
    await page.goto('/prestamos/nuevo');
    await page.getByTestId('prestamo-buscar-cliente').fill(`Cliente${s}`);
    await page.getByTestId('prestamo-opcion-cliente').filter({ hasText: `Cliente${s}` }).click();
    await expect(page.getByTestId('prestamo-cliente-elegido')).toContainText(`Cliente${s}`);

    // No se puede guardar sin ver el cronograma
    await expect(page.getByTestId('prestamo-guardar')).toHaveCount(0);
    await page.getByTestId('prestamo-previsualizar').click();
    await expect(page.getByText('Este campo es obligatorio.').first()).toBeVisible();

    await llenarCondiciones(page, { capital: '1000', tasa: '15 %', cuotas: 30 });
    await page.getByTestId('prestamo-previsualizar').click();
    await expect(page.getByTestId('previa-capital')).toContainText('S/ 1,000.00');
    await expect(page.getByTestId('previa-interes')).toContainText('S/ 150.00');
    await expect(page.getByTestId('previa-total')).toContainText('S/ 1,150.00');
    await expect(page.getByTestId('previa-cuota')).toContainText('S/ 38.34');
    await expect(page.getByTestId('previa-ultima-cuota')).toContainText('S/ 38.14');
    await expect(page.getByTestId('previa-efectivo')).toContainText('S/ 1,000.00');
    await expect(page.getByTestId('previa-fila')).toHaveCount(30);
    await expect(page.getByTestId('previa-fila').last()).toContainText('38.14');

    await page.getByTestId('prestamo-guardar').click();
    await expect(page).toHaveURL(/\/prestamos\/[0-9a-f-]{36}$/);
    await expect(page.getByTestId('prestamo-codigo')).toContainText(/P-\d{6}/);
    await expect(page.getByTestId('prestamo-estado')).toContainText('Activo');
    await expect(page.getByTestId('cuota-fila')).toHaveCount(30);
    await expect(page.getByTestId('resumen-total')).toContainText('S/ 1,150.00');
    await expect(page.getByTestId('resumen-saldo')).toContainText('S/ 1,150.00');
    await expect(page.getByTestId('resumen-interes')).toContainText('S/ 150.00');
    await expect(page.getByTestId('eventos')).toContainText(/Préstamo creado|Creado|creado/);

    const lista = await cuenta.api.ok('get', `/prestamos?clienteId=${c.id}`);
    expect(lista.total).toBe(1);
    expect(lista.items[0].total).toBe(1150);
  });

  test('caso 2: el mismo préstamo con redondeo S/ 1.00 → 29 × 39 + 19 (configuración del tenant)', async ({ page, cuenta }) => {
    const cfg = await cuenta.api.ok('get', '/configuracion');
    await cuenta.api.ok('put', '/configuracion', { ...cfg, pasoRedondeo: 1 });
    const s = unico();
    await cuenta.api.cliente({ nombres: `Redondeo${s}`, apellidos: 'Uno' });
    await page.goto('/prestamos/nuevo');
    await page.getByTestId('prestamo-buscar-cliente').fill(`Redondeo${s}`);
    await page.getByTestId('prestamo-opcion-cliente').filter({ hasText: `Redondeo${s}` }).click();
    await llenarCondiciones(page, { capital: '1000', tasa: '15 %', cuotas: 30 });
    await page.getByTestId('prestamo-previsualizar').click();
    await expect(page.getByTestId('previa-cuota')).toContainText('S/ 39.00');
    await expect(page.getByTestId('previa-ultima-cuota')).toContainText('S/ 19.00');
    await expect(page.getByTestId('previa-total')).toContainText('S/ 1,150.00');
  });

  test('caso 14: redondeo inválido (S/ 100 en 30 cuotas con paso S/ 1.00) se bloquea y sugiere una corrección', async ({ page, cuenta }) => {
    const cfg = await cuenta.api.ok('get', '/configuracion');
    await cuenta.api.ok('put', '/configuracion', { ...cfg, pasoRedondeo: 1 });
    const s = unico();
    await cuenta.api.cliente({ nombres: `Invalido${s}`, apellidos: 'Redondeo' });
    await page.goto('/prestamos/nuevo');
    await page.getByTestId('prestamo-buscar-cliente').fill(`Invalido${s}`);
    await page.getByTestId('prestamo-opcion-cliente').filter({ hasText: `Invalido${s}` }).click();
    await llenarCondiciones(page, { capital: '100', totalManual: '100', cuotas: 30 });
    await page.getByTestId('prestamo-previsualizar').click();
    await expect(page.getByTestId('previa-total')).toHaveCount(0);
    await expect(page.locator('app-aviso')).toContainText(/redondeo|última cuota/i);
    await expect(page.getByTestId('prestamo-guardar')).toHaveCount(0);
  });

  test('caso 6: monto manual S/ 6,249.12 en 12 cuotas mensuales de S/ 520.76 sin tasa', async ({ page, cuenta }) => {
    const s = unico();
    await cuenta.api.cliente({ nombres: `Manual${s}`, apellidos: 'Mensual' });
    await page.goto('/prestamos/nuevo');
    await page.getByTestId('prestamo-buscar-cliente').fill(`Manual${s}`);
    await page.getByTestId('prestamo-opcion-cliente').filter({ hasText: `Manual${s}` }).click();
    await llenarCondiciones(page, { capital: '5000', totalManual: '6249.12', modalidad: 'Mensual', cuotas: 12, regla: 'Un día fijo del mes', diaPago: 15 });
    await page.getByTestId('prestamo-previsualizar').click();
    await expect(page.getByTestId('previa-total')).toContainText('S/ 6,249.12');
    await expect(page.getByTestId('previa-interes')).toContainText('S/ 1,249.12');
    await expect(page.getByTestId('previa-cuota')).toContainText('S/ 520.76');
    await expect(page.getByTestId('previa-fila')).toHaveCount(12);
    await page.getByTestId('prestamo-guardar').click();
    await expect(page.getByTestId('cuota-fila')).toHaveCount(12);
    await expect(page.getByTestId('resumen-total')).toContainText('S/ 6,249.12');
  });

  test('casos 3 y 5: mensual a fin de mes y día 31 ajustan febrero y meses de 30 días', async ({ page, cuenta }) => {
    const s = unico();
    await cuenta.api.cliente({ nombres: `FinMes${s}`, apellidos: 'Mensual' });
    await page.goto('/prestamos/nuevo');
    await page.getByTestId('prestamo-buscar-cliente').fill(`FinMes${s}`);
    await page.getByTestId('prestamo-opcion-cliente').filter({ hasText: `FinMes${s}` }).click();
    // Entrega en agosto de 2026: la primera cuota cae en setiembre
    await llenarCondiciones(page, { capital: '1000', sinInteres: true, modalidad: 'Mensual', cuotas: 8, regla: 'A fin de mes', entrega: '20/08/2026' });
    await page.getByTestId('prestamo-previsualizar').click();
    await expect(page.getByTestId('previa-fila')).toHaveCount(8);
    const fechas = async () => (await page.getByTestId('previa-fila').allInnerTexts()).map((t) => t.split(/\s+/)[1]);
    expect(await fechas()).toEqual(['30/09/2026', '31/10/2026', '30/11/2026', '31/12/2026', '31/01/2027', '28/02/2027', '31/03/2027', '30/04/2027']);

    await elegir(page, 'prestamo-regla-mensual', 'Un día fijo del mes');
    await page.getByTestId('prestamo-dia-pago').fill('31');
    await page.getByTestId('prestamo-previsualizar').click();
    await expect(page.getByTestId('previa-fila')).toHaveCount(8);
    expect(await fechas()).toEqual(['30/09/2026', '31/10/2026', '30/11/2026', '31/12/2026', '31/01/2027', '28/02/2027', '31/03/2027', '30/04/2027']);
  });

  test('registrar un cliente nuevo desde el préstamo y volver con él elegido', async ({ page, cuenta }) => {
    expect(cuenta.token).toBeTruthy();
    const s = unico();
    await page.goto('/prestamos/nuevo');
    await page.getByTestId('prestamo-cliente-nuevo').click();
    await expect(page).toHaveURL(/\/clientes\/nuevo\?volver=prestamo/);
    await page.getByTestId('cliente-nombres').fill(`Nuevo${s}`);
    await page.getByTestId('cliente-apellidos').fill('Desde Prestamo');
    await page.getByTestId('cliente-telefono').fill('955443322');
    await page.getByTestId('cliente-guardar').click();
    await expect(page).toHaveURL(/\/prestamos\/nuevo/);
    await expect(page.getByTestId('prestamo-cliente-elegido')).toContainText(`Nuevo${s}`);
  });
});

test.describe('HU-08 Ver préstamo, lista y anulación', () => {
  test('lista con filtros por código, estado, modalidad y atraso; detalle con cronograma, pagos y eventos', async ({ page, cuenta }) => {
    const { api } = cuenta;
    const s = unico();
    const c = await api.cliente({ nombres: `Lista${s}`, apellidos: 'Filtros' });
    const diario = await api.prestamo(c.id, { capital: 300, numeroCuotas: 10, fechaEntrega: dias(-5) }); // atrasado
    const libre = await api.prestamo(c.id, { capital: 500, modalidad: 'FechaLibre', numeroCuotas: 1, fechaEntrega: dias(0), fechaPrimeraCuota: dias(20) });

    await page.goto('/prestamos');
    await expect(page.getByTestId('prestamo-fila')).toHaveCount(2);
    await page.getByTestId('prestamos-codigo').fill(diario.codigo);
    await expect(page.getByTestId('prestamo-fila')).toHaveCount(1);
    await expect(page.getByTestId('prestamo-fila')).toContainText(diario.codigo);
    await page.getByTestId('prestamos-codigo').fill('');
    await expect(page.getByTestId('prestamo-fila')).toHaveCount(2);

    await elegir(page, 'prestamos-modalidad', 'Fecha libre');
    await expect(page.getByTestId('prestamo-fila')).toHaveCount(1);
    await expect(page.getByTestId('prestamo-fila')).toContainText(libre.codigo);
    await elegir(page, 'prestamos-modalidad', /Todas|Todos/);
    await expect(page.getByTestId('prestamo-fila')).toHaveCount(2);

    await elegir(page, 'prestamos-atrasado', /Atrasados|Con atraso|Sí/);
    await expect(page.getByTestId('prestamo-fila')).toHaveCount(1);
    await expect(page.getByTestId('prestamo-fila')).toContainText(diario.codigo);

    await page.getByTestId('prestamo-enlace').click();
    await expect(page.getByTestId('prestamo-codigo')).toContainText(diario.codigo);
    await expect(page.getByTestId('prestamo-estado')).toContainText('Atrasado');
    await expect(page.getByTestId('cuota-fila')).toHaveCount(10);
    await expect(page.getByTestId('estado-vacio')).toContainText('Aún no hay pagos');
    await page.getByTestId('prestamo-cliente').click();
    await expect(page.getByTestId('cliente-titulo')).toContainText(`Lista${s}`);
  });

  test('anular un préstamo sin pagos exige motivo; con pagos no se ofrece', async ({ page, cuenta }) => {
    const { api } = cuenta;
    const c = await api.cliente();
    const sinPagos = await api.prestamo(c.id, { capital: 200, numeroCuotas: 4, fechaEntrega: dias(-1) });
    const conPagos = await api.prestamo(c.id, { capital: 200, numeroCuotas: 4, fechaEntrega: dias(-1) });
    await api.pagar(conPagos, 50, { fechaPago: hoy() });

    await page.goto(`/prestamos/${conPagos.id}`);
    await expect(page.getByTestId('prestamo-codigo')).toContainText(conPagos.codigo);
    await expect(page.getByTestId('accion-anular')).toHaveCount(0);

    await page.goto(`/prestamos/${sinPagos.id}`);
    await page.getByTestId('accion-anular').click();
    await page.getByTestId('dialogo-confirmar').click();
    await expect(page.getByText('Este campo es obligatorio.')).toBeVisible(); // motivo requerido
    await page.getByTestId('dialogo-motivo').fill('Se registró por error');
    await page.getByTestId('dialogo-confirmar').click();
    await expect(page.getByTestId('prestamo-estado')).toContainText('Anulado');
    await expect(page.getByTestId('accion-anular')).toHaveCount(0);
    await expect(page.getByTestId('accion-pagar')).toHaveCount(0);
    for (const e of await page.getByTestId('cuota-estado').all()) await expect(e).toContainText('Anulada');
    expect(await texto(page.getByTestId('eventos'))).toMatch(/Anulado|anulado/);
    expect((await api.detalle(sinPagos.id)).estado).toBe('Anulado');
  });
});

test.describe('Caso 4: mensual día 15 con 31 cuotas', () => {
  test('las 31 cuotas caen el 15 de meses consecutivos', async ({ page, cuenta }) => {
    const s = unico();
    await cuenta.api.cliente({ nombres: `Quincena${s}`, apellidos: 'Mensual' });
    await page.goto('/prestamos/nuevo');
    await page.getByTestId('prestamo-buscar-cliente').fill(`Quincena${s}`);
    await page.getByTestId('prestamo-opcion-cliente').filter({ hasText: `Quincena${s}` }).click();
    await llenarCondiciones(page, { capital: '3100', sinInteres: true, modalidad: 'Mensual', cuotas: 31, regla: 'Un día fijo del mes', diaPago: 15, entrega: '20/08/2026' });
    await page.getByTestId('prestamo-previsualizar').click();
    await expect(page.getByTestId('previa-fila')).toHaveCount(31);
    const fechas = (await page.getByTestId('previa-fila').allInnerTexts()).map((t) => t.split(/\s+/)[1]);
    expect(fechas.every((f) => f.startsWith('15/'))).toBeTruthy();
    expect([fechas[0], fechas[30]]).toEqual(['15/09/2026', '15/03/2029']);
    expect(new Set(fechas).size).toBe(31);
  });
});
