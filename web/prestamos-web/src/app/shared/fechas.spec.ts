import {
  aFecha,
  aIso,
  fechaCorta,
  fechaHora,
  hoyEnZona,
  leerFechaCorta,
  primeraCuotaPorDefecto,
} from './fechas';

describe('fechas', () => {
  it('convierte sin desfase de zona horaria', () => {
    expect(aIso(aFecha('2026-03-01'))).toBe('2026-03-01');
    expect(fechaCorta('2026-12-31')).toBe('31/12/2026');
  });

  it('calcula hoy según la zona del tenant', () => {
    const instante = new Date('2026-12-20T03:00:00Z');
    expect(hoyEnZona('America/Lima', instante)).toBe('2026-12-19');
    expect(fechaHora('2026-12-20T03:00:00Z', 'America/Lima')).toBe('19/12/2026 22:00');
  });

  it('interpreta dd/MM/yyyy y rechaza fechas inexistentes', () => {
    expect(aIso(leerFechaCorta('5/02/2027')!)).toBe('2027-02-05');
    expect(leerFechaCorta('31/02/2027')).toBeNull();
    expect(leerFechaCorta('2027-02-01')).toBeNull();
  });

  it('propone la primera cuota por modalidad', () => {
    const entrega = aFecha('2027-01-31');
    const iso = (m: string, r: string | null = null, d: number | null = null) => {
      const f = primeraCuotaPorDefecto(entrega, m, r, d);
      return f && aIso(f);
    };
    expect(iso('Diario')).toBe('2027-02-01');
    expect(iso('Semanal')).toBe('2027-02-07');
    expect(iso('Mensual', 'DiaFijo', 31)).toBe('2027-02-28');
    expect(iso('Mensual', 'DiaFijo', 15)).toBe('2027-02-15');
    expect(iso('Mensual', 'FinDeMes')).toBe('2027-02-28');
    expect(iso('FechaLibre')).toBeNull();
  });
});
