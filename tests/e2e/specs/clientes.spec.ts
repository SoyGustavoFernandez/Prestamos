import { expect, test, elegir } from '../support/fixtures';
import { dias } from '../support/fechas';
import { dniUnico, telefonoUnico, unico } from '../support/api';

test.describe('HU-02, HU-08, HU-14 Clientes', () => {
  test('registrar cliente con validaciones de DNI y teléfono, y DNI duplicado', async ({ page, cuenta }) => {
    const s = unico();
    const dni = dniUnico();
    await page.goto('/clientes');
    await page.getByTestId('cliente-nuevo').click();
    await expect(page).toHaveURL(/\/clientes\/nuevo/);

    // Validaciones en el cliente
    await page.getByTestId('cliente-guardar').click();
    await expect(page.getByText('Este campo es obligatorio.').first()).toBeVisible();
    await page.getByTestId('cliente-nombres').fill(`Luis${s}`);
    await page.getByTestId('cliente-apellidos').fill('Quispe Ficticio');
    await page.getByTestId('cliente-dni').fill('1234567');
    await page.getByTestId('cliente-telefono').fill('812345678');
    await page.getByTestId('cliente-guardar').click();
    await expect(page.getByText('El DNI debe tener 8 dígitos.')).toBeVisible();
    await expect(page.getByText('Ingrese un celular peruano de 9 dígitos (empieza en 9).')).toBeVisible();
    await expect(page).toHaveURL(/\/clientes\/nuevo/);

    // Datos válidos (teléfono con espacios y prefijo +51)
    await page.getByTestId('cliente-dni').fill(dni);
    await page.getByTestId('cliente-telefono').fill('+51 987 654 321');
    await page.getByTestId('cliente-direccion').fill('Av. Ficticia 123');
    await page.getByTestId('cliente-guardar').click();
    await expect(page.getByTestId('cliente-titulo')).toContainText(`Luis${s} Quispe Ficticio`);
    await expect(page.getByTestId('cliente-saldo')).toContainText('S/ 0.00');
    await expect(page.getByTestId('estado-vacio')).toContainText('aún no tiene préstamos');

    // El teléfono se guarda normalizado (51XXXXXXXXX)
    const lista = await cuenta.api.ok('post', '/clientes/buscar', { texto: dni });
    expect(lista.items[0].telefono).toBe('51987654321');

    // DNI duplicado: error del servidor visible en el campo
    await page.goto('/clientes/nuevo');
    await page.getByTestId('cliente-nombres').fill('Otra');
    await page.getByTestId('cliente-apellidos').fill('Persona');
    await page.getByTestId('cliente-dni').fill(dni);
    await page.getByTestId('cliente-telefono').fill('912345678');
    await page.getByTestId('cliente-guardar').click();
    await expect(page.getByTestId('cliente-dni')).toHaveAttribute('aria-invalid', 'true');
    await expect(page).toHaveURL(/\/clientes\/nuevo/);
  });

  test('buscar por nombre, DNI y teléfono; filtrar activos; desactivar y reactivar', async ({ page, cuenta }) => {
    const { api } = cuenta;
    const s = unico();
    const dni = dniUnico();
    const tel = telefonoUnico();
    const a = await api.cliente({ nombres: `Maria${s}`, apellidos: 'Cardenas', dni, telefono: tel });
    await api.cliente({ nombres: `Pedro${s}`, apellidos: 'Valdivia' });

    await page.goto('/clientes');
    await expect(page.getByTestId('cliente-fila')).toHaveCount(2);

    const buscar = page.getByTestId('clientes-buscar');
    await buscar.fill(`maria${s}`.toUpperCase()); // sin distinguir mayúsculas
    await expect(page.getByTestId('cliente-fila')).toHaveCount(1);
    await expect(page.getByTestId('cliente-fila')).toContainText(`Maria${s}`);

    await buscar.fill(dni);
    await expect(page.getByTestId('cliente-fila')).toHaveCount(1);
    await expect(page.getByTestId('cliente-fila')).toContainText(`Maria${s}`);

    await buscar.fill(tel.slice(2, 8));
    await expect(page.getByTestId('cliente-fila')).toHaveCount(1);

    await buscar.fill('zzzz-inexistente');
    await expect(page.getByTestId('estado-vacio')).toBeVisible();

    // Los datos personales no viajan en la URL de ninguna petición de búsqueda
    const urls: string[] = [];
    page.on('request', (r) => urls.push(r.url()));
    await buscar.fill(dni);
    await expect(page.getByTestId('cliente-fila')).toHaveCount(1);
    expect(urls.filter((u) => u.includes(dni) || u.includes(tel))).toEqual([]);

    // Desactivar
    await page.getByTestId('cliente-enlace').click();
    await expect(page.getByTestId('cliente-titulo')).toContainText(`Maria${s}`);
    await page.getByTestId('cliente-activar').click();
    await page.getByTestId('dialogo-confirmar').click();
    await expect(page.getByTestId('cliente-activar')).toHaveText(/^\s*Activar\s*$/);
    const inactivo = await api.ok('get', `/clientes/${a.id}`);
    expect(inactivo.activo).toBe(false);
    // Un cliente inactivo no puede recibir préstamos (D-F17)
    const r = await api.crudo('post', '/prestamos', {
      clienteId: a.id, capital: 100, tipoInteres: 'SinInteres', modalidad: 'Diario', numeroCuotas: 2, fechaEntrega: dias(0),
    });
    expect(r.status()).toBe(422);
    expect((await r.json()).code).toBe('cliente_inactivo');

    // El filtro «Activos» lo oculta; «Inactivos» lo muestra
    await page.goto('/clientes');
    await elegir(page, 'clientes-filtro-activo', 'Inactivos');
    await expect(page.getByTestId('cliente-fila')).toHaveCount(1);
    await expect(page.getByTestId('cliente-fila')).toContainText(`Maria${s}`);

    // Reactivar
    await page.getByTestId('cliente-enlace').click();
    await page.getByTestId('cliente-activar').click();
    await expect.poll(async () => (await api.ok('get', `/clientes/${a.id}`)).activo).toBe(true);
  });

  test('editar un cliente conserva el historial y el detalle muestra sus préstamos', async ({ page, cuenta }) => {
    const { api } = cuenta;
    const s = unico();
    const c = await api.cliente({ nombres: `Rosa${s}`, apellidos: 'Huaman' });
    const p = await api.prestamo(c.id, { capital: 200, numeroCuotas: 4, fechaEntrega: dias(-1) });

    await page.goto(`/clientes/${c.id}`);
    await expect(page.getByTestId('cliente-saldo')).toContainText('S/ 200.00');
    await expect(page.getByText(p.codigo)).toBeVisible();

    await page.getByTestId('cliente-editar').click();
    await expect(page.getByTestId('cliente-nombres')).toHaveValue(`Rosa${s}`);
    await page.getByTestId('cliente-notas').fill('Paga los sábados');
    await page.getByTestId('cliente-guardar').click();
    await expect(page.getByTestId('cliente-titulo')).toContainText(`Rosa${s}`);
    await expect(page.getByText('Paga los sábados')).toBeVisible();

    // Nuevo préstamo desde el detalle abre el formulario con el cliente elegido
    await page.getByTestId('cliente-nuevo-prestamo').click();
    await expect(page.getByTestId('prestamo-cliente-elegido')).toContainText(`Rosa${s}`);
  });
});
