/** Acepta `1234.5`, `1,234.56` y `12,50`. Máximo 2 decimales. */
export function leerMonto(texto: string | null | undefined): number | null {
  const t = (texto ?? '').trim();
  if (/^\d{1,3}(,\d{3})+(\.\d{1,2})?$/.test(t)) return Number(t.replace(/,/g, ''));
  if (/^\d+([.,]\d{1,2})?$/.test(t)) return Number(t.replace(',', '.'));
  return null;
}

/** 0.15 → 15, sin residuos binarios. */
export function aPorcentaje(tasa: number): number {
  return Math.round(tasa * 1_000_000) / 10_000;
}

export function desdePorcentaje(porcentaje: number): number {
  return Math.round(porcentaje * 10_000) / 1_000_000;
}

/** UUID v4; `randomUUID` no existe en contextos no seguros (p. ej. IP local por http). */
export function nuevoUuid(): string {
  if (typeof crypto.randomUUID === 'function') return crypto.randomUUID();
  const b = crypto.getRandomValues(new Uint8Array(16));
  b[6] = (b[6] & 0x0f) | 0x40;
  b[8] = (b[8] & 0x3f) | 0x80;
  const h = Array.from(b, (x) => x.toString(16).padStart(2, '0')).join('');
  return `${h.slice(0, 8)}-${h.slice(8, 12)}-${h.slice(12, 16)}-${h.slice(16, 20)}-${h.slice(20)}`;
}
