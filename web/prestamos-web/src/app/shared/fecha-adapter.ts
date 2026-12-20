import { Injectable, Provider } from '@angular/core';
import {
  DateAdapter,
  MAT_DATE_FORMATS,
  MAT_DATE_LOCALE,
  MatDateFormats,
  NativeDateAdapter,
} from '@angular/material/core';
import { MatDatepickerIntl } from '@angular/material/datepicker';

import { aIso, fechaCorta, leerFechaCorta } from './fechas';

@Injectable()
export class FechaPeruAdapter extends NativeDateAdapter {
  override getFirstDayOfWeek(): number {
    return 1;
  }

  override parse(valor: unknown): Date | null {
    if (typeof valor !== 'string' || !valor.trim()) return null;
    return leerFechaCorta(valor) ?? this.invalid();
  }

  override format(fecha: Date, formato: unknown): string {
    if (formato === 'corta') return fechaCorta(aIso(fecha));
    return super.format(fecha, formato as object);
  }
}

const formatos: MatDateFormats = {
  parse: { dateInput: 'corta' },
  display: {
    dateInput: 'corta',
    monthYearLabel: { year: 'numeric', month: 'short' },
    dateA11yLabel: { year: 'numeric', month: 'long', day: 'numeric' },
    monthYearA11yLabel: { year: 'numeric', month: 'long' },
  },
};

class CalendarioEnEspanol extends MatDatepickerIntl {
  override calendarLabel = 'Calendario';
  override openCalendarLabel = 'Abrir calendario';
  override closeCalendarLabel = 'Cerrar calendario';
  override prevMonthLabel = 'Mes anterior';
  override nextMonthLabel = 'Mes siguiente';
  override prevYearLabel = 'Año anterior';
  override nextYearLabel = 'Año siguiente';
  override prevMultiYearLabel = 'Años anteriores';
  override nextMultiYearLabel = 'Años siguientes';
  override switchToMonthViewLabel = 'Elegir día';
  override switchToMultiYearViewLabel = 'Elegir mes y año';
}

export const proveedoresDeFecha: Provider[] = [
  { provide: MAT_DATE_LOCALE, useValue: 'es-PE' },
  { provide: DateAdapter, useClass: FechaPeruAdapter },
  { provide: MAT_DATE_FORMATS, useValue: formatos },
  { provide: MatDatepickerIntl, useClass: CalendarioEnEspanol },
];
