/** Fechas de negocio de la zona del tenant por defecto (America/Lima). */
export const ZONA = 'America/Lima';

export function hoy(): string {
  const p = new Intl.DateTimeFormat('en-US', { timeZone: ZONA, year: 'numeric', month: '2-digit', day: '2-digit' }).formatToParts(new Date());
  const v = (t: string) => p.find((x) => x.type === t)!.value;
  return `${v('year')}-${v('month')}-${v('day')}`;
}

/** Suma días a una fecha `yyyy-MM-dd` sin pasar por zonas horarias. */
export function sumarDias(iso: string, dias: number): string {
  const [a, m, d] = iso.split('-').map(Number);
  const f = new Date(Date.UTC(a, m - 1, d + dias));
  return f.toISOString().slice(0, 10);
}

export const dias = (n: number) => sumarDias(hoy(), n);

/** `yyyy-MM-dd` → `dd/MM/yyyy`. */
export function corta(iso: string): string {
  const [a, m, d] = iso.split('-');
  return `${d}/${m}/${a}`;
}
