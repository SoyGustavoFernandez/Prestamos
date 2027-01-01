import { expect, test } from '@playwright/test';
import { nuevoContexto, registrar, unico } from '../support/api';

test.describe('Acceso (registro, login, rutas protegidas)', () => {
  test('una ruta protegida sin sesión lleva al login', async ({ page }) => {
    await page.goto('/clientes');
    await expect(page).toHaveURL(/\/login/);
    await expect(page.getByTestId('login-enviar')).toBeVisible();
  });

  test('registro self-service crea el negocio y entra al tablero vacío; cerrar sesión y volver a entrar', async ({ page }) => {
    const s = unico();
    const email = `ui.${s}@prestamos.test`;
    await page.goto('/registro');
    await page.getByTestId('registro-negocio').fill(`Negocio UI ${s}`);
    await page.getByTestId('registro-nombre').fill('Dueña de Prueba');
    await page.getByTestId('registro-email').fill(email);
    await page.getByTestId('registro-password').fill('Clave-E2E-2026a');
    await page.getByTestId('registro-terminos').locator('input').setChecked(true);
    await page.getByTestId('registro-enviar').click();

    await expect(page.getByTestId('total-por-cobrar-hoy')).toBeVisible();
    await expect(page.getByTestId('total-por-cobrar-hoy')).toContainText('S/ 0.00');
    await expect(page.getByTestId('total-capital-calle')).toContainText('S/ 0.00');

    await page.getByTestId('nav-configuracion').click();
    await page.getByTestId('cerrar-sesion').click();
    await expect(page).toHaveURL(/\/login/);

    // Sin sesión no se puede volver al tablero
    await page.goto('/');
    await expect(page).toHaveURL(/\/login/);

    await page.getByTestId('login-email').fill(email);
    await page.getByTestId('login-password').fill('Clave-E2E-2026a');
    await page.getByTestId('login-enviar').click();
    await expect(page.getByTestId('total-por-cobrar-hoy')).toBeVisible();
  });

  test('el registro valida contraseña débil y correo repetido', async ({ page }) => {
    const ctx = await nuevoContexto();
    const existente = await registrar(ctx);
    await page.goto('/registro');
    await page.getByTestId('registro-negocio').fill('Negocio Dos');
    await page.getByTestId('registro-nombre').fill('Otra Persona');
    await page.getByTestId('registro-email').fill(existente.email);
    await page.getByTestId('registro-password').fill('corta');
    await page.getByTestId('registro-terminos').locator('input').setChecked(true);
    await page.getByTestId('registro-enviar').click();
    await expect(page.getByText('Use al menos 10 caracteres')).toBeVisible();

    await page.getByTestId('registro-password').fill('Clave-E2E-2026a');
    await page.getByTestId('registro-enviar').click();
    await expect(page.getByRole('alert').or(page.locator('app-aviso')).first()).toContainText(/correo|email|registrad|uso/i);
    await expect(page).toHaveURL(/\/registro/);
    await ctx.dispose();
  });

  test('credenciales inválidas muestran un error genérico y no entran', async ({ page }) => {
    const ctx = await nuevoContexto();
    const cuenta = await registrar(ctx);
    await page.goto('/login');
    await page.getByTestId('login-email').fill(cuenta.email);
    await page.getByTestId('login-password').fill('Equivocada-2026a');
    await page.getByTestId('login-enviar').click();
    await expect(page.getByTestId('error-formulario').or(page.locator('app-aviso')).first()).toContainText(/incorrect|inválid|credencial/i);
    await expect(page).toHaveURL(/\/login/);
    await ctx.dispose();
  });
});
