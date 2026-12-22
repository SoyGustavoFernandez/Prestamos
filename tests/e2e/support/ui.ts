import { Page } from '@playwright/test';
import { elegir, fecha } from './fixtures';

export interface CondicionesUi {
  capital: string;
  /** Texto de la tasa en el selector, p. ej. `15 %`. Si se omite y `sinInteres` tampoco, se usa `tasa`. */
  tasa?: string;
  sinInteres?: boolean;
  totalManual?: string;
  cuotaManual?: string;
  modalidad?: 'Diario' | 'Semanal' | 'Mensual' | 'Fecha libre';
  cuotas?: number;
  regla?: 'Un día fijo del mes' | 'A fin de mes';
  diaPago?: number;
  /** Solo mensual con tasa: elige "Todo al final (cada mes solo interés)". */
  capitalAlFinal?: boolean;
  /** `dd/MM/yyyy`. Si se omite, queda la fecha de hoy. */
  entrega?: string;
  primera?: string;
}

/** Completa el formulario de condiciones de préstamo (nuevo y renovar) por la interfaz. */
export async function llenarCondiciones(page: Page, c: CondicionesUi) {
  if (c.modalidad) await elegir(page, 'prestamo-modalidad', c.modalidad);
  await page.getByTestId('prestamo-capital').fill(c.capital);
  if (c.sinInteres) await elegir(page, 'prestamo-tipo-interes', 'Sin interés');
  else if (c.totalManual) {
    await elegir(page, 'prestamo-tipo-interes', 'Total manual');
    await page.getByTestId('prestamo-total-manual').fill(c.totalManual);
    if (c.cuotaManual) await page.getByTestId('prestamo-cuota-manual').fill(c.cuotaManual);
  } else if (c.tasa) await elegir(page, 'prestamo-tasa', c.tasa);
  if (c.cuotas !== undefined && c.modalidad !== 'Fecha libre') await page.getByTestId('prestamo-cuotas').fill(String(c.cuotas));
  if (c.modalidad === 'Mensual') {
    if (c.regla) await elegir(page, 'prestamo-regla-mensual', c.regla);
    if (c.diaPago) await page.getByTestId('prestamo-dia-pago').fill(String(c.diaPago));
  }
  if (c.capitalAlFinal) await elegir(page, 'prestamo-forma-capital', /^Todo al final/);
  if (c.entrega) await fecha(page, 'prestamo-fecha-entrega', c.entrega);
  if (c.primera) await fecha(page, 'prestamo-fecha-primera', c.primera);
}
