/** Las fechas de negocio son textos `yyyy-MM-dd`; nunca se convierten a UTC. */
const dos = (n: number) => String(n).padStart(2, '0');

export function aIso(fecha: Date): string {
  return `${fecha.getFullYear()}-${dos(fecha.getMonth() + 1)}-${dos(fecha.getDate())}`;
}

/** Fecha local a medianoche (para el selector de fechas). */
export function aFecha(iso: string): Date {
  const [a, m, d] = iso.split('-').map(Number);
  return new Date(a, m - 1, d);
}

export function fechaCorta(iso: string | null | undefined): string {
  if (!iso) return '';
  const [a, m, d] = iso.slice(0, 10).split('-');
  return `${d}/${m}/${a}`;
}

/** Interpreta `dd/MM/yyyy`; devuelve `null` si la fecha no existe. */
export function leerFechaCorta(texto: string): Date | null {
  const partes = /^\s*(\d{1,2})[/-](\d{1,2})[/-](\d{4})\s*$/.exec(texto);
  if (!partes) return null;
  const [dia, mes, anio] = [Number(partes[1]), Number(partes[2]), Number(partes[3])];
  const fecha = new Date(anio, mes - 1, dia);
  return fecha.getDate() === dia && fecha.getMonth() === mes - 1 ? fecha : null;
}

export function hoyEnZona(zona: string, ahora = new Date()): string {
  const partes = new Intl.DateTimeFormat('en-US', {
    timeZone: zona,
    year: 'numeric',
    month: '2-digit',
    day: '2-digit',
  }).formatToParts(ahora);
  const valor = (tipo: string) => partes.find((p) => p.type === tipo)?.value ?? '';
  return `${valor('year')}-${valor('month')}-${valor('day')}`;
}

/** Instante UTC mostrado como `dd/MM/yyyy HH:mm` en la zona del tenant. */
export function fechaHora(iso: string | null | undefined, zona: string): string {
  if (!iso) return '';
  const instante = new Date(iso);
  const hora = new Intl.DateTimeFormat('en-GB', {
    timeZone: zona,
    hour: '2-digit',
    minute: '2-digit',
    hourCycle: 'h23',
  }).format(instante);
  return `${fechaCorta(hoyEnZona(zona, instante))} ${hora}`;
}

/** Valor por defecto de la primera cuota (RN-02). Fecha libre no tiene. */
export function primeraCuotaPorDefecto(
  entrega: Date,
  modalidad: string,
  regla: string | null,
  diaFijo: number | null,
): Date | null {
  const [a, m, d] = [entrega.getFullYear(), entrega.getMonth(), entrega.getDate()];
  if (modalidad === 'Diario') return new Date(a, m, d + 1);
  if (modalidad === 'Semanal') return new Date(a, m, d + 7);
  if (modalidad !== 'Mensual') return null;
  const ultimo = new Date(a, m + 2, 0).getDate();
  const dia = regla === 'FinDeMes' ? ultimo : Math.min(diaFijo || d, ultimo);
  return new Date(a, m + 1, dia);
}
