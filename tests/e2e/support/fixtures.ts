import { expect, Locator, Page, test as base } from '@playwright/test';
import { Cuenta, registrar } from './api';

type Fixtures = {
  /** Tenant nuevo; la cookie de refresco queda en el contexto del navegador, así que `page.goto` ya entra con sesión. */
  cuenta: Cuenta;
};

export const test = base.extend<Fixtures>({
  cuenta: async ({ context }, use) => {
    // `context.request` comparte la cookie `prestamos_refresh` con la página.
    const cuenta = await registrar(context.request);
    await use(cuenta);
  },
});
export { expect };

/** Abre un `mat-select` y elige una opción por su texto visible. */
export async function elegir(page: Page, testId: string, opcion: string | RegExp) {
  await page.getByTestId(testId).click();
  await page.getByRole('option', { name: opcion, exact: typeof opcion === 'string' }).click();
}

/** Escribe en un campo de fecha `dd/MM/yyyy`. */
export async function fecha(page: Page, testId: string, valor: string) {
  const campo = page.getByTestId(testId);
  await campo.fill(valor);
  await campo.blur();
}

/** Texto visible normalizado (los importes usan espacio de no separación). */
export async function texto(l: Locator) {
  return (await l.innerText()).replace(/\u00a0/g, ' ').replace(/\s+/g, ' ').trim();
}

/** Mensaje emergente (snackbar). */
export const aviso = (page: Page, parte: string | RegExp) => page.locator('mat-snack-bar-container').filter({ hasText: parte });
