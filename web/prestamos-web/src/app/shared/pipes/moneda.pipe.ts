import { Pipe, PipeTransform } from '@angular/core';

const formato = new Intl.NumberFormat('en-US', {
  minimumFractionDigits: 2,
  maximumFractionDigits: 2,
});

/** `S/ 1,234.56`. El espacio es de no separación para que el importe no se parta en dos líneas. */
export function formatearMoneda(valor: number): string {
  return `${valor < 0 ? '-' : ''}S/\u00a0${formato.format(Math.abs(valor))}`;
}

@Pipe({ name: 'moneda' })
export class MonedaPipe implements PipeTransform {
  transform(valor: number | null | undefined): string {
    return valor === null || valor === undefined ? '' : formatearMoneda(valor);
  }
}
