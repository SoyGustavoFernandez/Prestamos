import { aPorcentaje, desdePorcentaje, leerMonto, nuevoUuid } from './numeros';

describe('numeros', () => {
  it('lee montos', () => {
    expect(leerMonto('1,234.56')).toBe(1234.56);
    expect(leerMonto('12,50')).toBe(12.5);
    expect(leerMonto(' 1000 ')).toBe(1000);
    expect(leerMonto('1.234')).toBeNull();
    expect(leerMonto('-5')).toBeNull();
    expect(leerMonto('')).toBeNull();
  });

  it('convierte tasas y genera UUID', () => {
    expect(aPorcentaje(0.07)).toBe(7);
    expect(desdePorcentaje(12.5)).toBe(0.125);
    expect(nuevoUuid()).toMatch(/^[0-9a-f-]{36}$/);
  });
});
