import { aFecha, aIso, fechaCorta } from '../fechas';

/** Dato automático de una plantilla: lo que ve la persona en lugar de `{{Cliente.Nombre}}`. */
export interface Dato {
  clave: string;
  etiqueta: string;
  ejemplo: string;
}

export interface GrupoDatos {
  titulo: string;
  datos: Dato[];
}

export const CRONOGRAMA = 'Cronograma';

function sumarDias(iso: string, dias: number): string {
  const fecha = aFecha(iso);
  fecha.setDate(fecha.getDate() + dias);
  return fechaCorta(aIso(fecha));
}

/** Mismos datos ficticios que usa la API en el PDF de ejemplo. */
export function datosContrato(hoy: string, prestamista?: { nombre: string | null; dni: string | null }): GrupoDatos[] {
  return [
    {
      titulo: 'Del cliente',
      datos: [
        { clave: 'Cliente.Nombre', etiqueta: 'Nombre del cliente', ejemplo: 'Juan Ejemplo Prueba' },
        { clave: 'Cliente.DNI', etiqueta: 'DNI del cliente', ejemplo: '00000000' },
        { clave: 'Cliente.Direccion', etiqueta: 'Dirección del cliente', ejemplo: 'Av. Ejemplo 123' },
      ],
    },
    {
      titulo: 'Del préstamo',
      datos: [
        { clave: 'Prestamo.Capital', etiqueta: 'Monto prestado', ejemplo: '1,000.00' },
        { clave: 'Prestamo.CapitalEnLetras', etiqueta: 'Monto prestado en letras', ejemplo: 'MIL CON 00/100 SOLES' },
        { clave: 'Prestamo.Total', etiqueta: 'Total a devolver', ejemplo: '1,150.00' },
        { clave: 'Prestamo.TasaInteres', etiqueta: 'Tasa de interés', ejemplo: '15%' },
        { clave: 'Prestamo.Modalidad', etiqueta: 'Modalidad de pago', ejemplo: 'Semanal' },
        { clave: 'Prestamo.NumeroCuotas', etiqueta: 'Número de cuotas', ejemplo: '4' },
        { clave: 'Prestamo.MontoCuota', etiqueta: 'Monto de cada cuota', ejemplo: '287.50' },
        { clave: 'Prestamo.FechaEntrega', etiqueta: 'Fecha de entrega', ejemplo: fechaCorta(hoy) },
        { clave: 'Prestamo.FechaPrimeraCuota', etiqueta: 'Fecha de la primera cuota', ejemplo: sumarDias(hoy, 7) },
        { clave: 'Prestamo.FechaUltimaCuota', etiqueta: 'Fecha de la última cuota', ejemplo: sumarDias(hoy, 28) },
      ],
    },
    {
      titulo: 'Suyos y de la firma',
      datos: [
        { clave: 'Prestamista.Nombre', etiqueta: 'Su nombre', ejemplo: prestamista?.nombre || '—' },
        { clave: 'Prestamista.DNI', etiqueta: 'Su DNI', ejemplo: prestamista?.dni || '—' },
        { clave: 'Fecha.Hoy', etiqueta: 'Fecha del contrato', ejemplo: fechaCorta(hoy) },
      ],
    },
  ];
}

/** `dias`: diferencia entre el vencimiento de la cuota de ejemplo y hoy (negativa si está atrasada). */
export function datosMensaje(hoy: string, dias: number): GrupoDatos[] {
  return [
    {
      titulo: 'Datos del cliente y su cuota',
      datos: [
        { clave: 'Cliente.Nombre', etiqueta: 'Nombre del cliente', ejemplo: 'Juan Ejemplo Prueba' },
        { clave: 'Cuota.Fecha', etiqueta: 'Fecha de vencimiento', ejemplo: sumarDias(hoy, dias) },
        { clave: 'Cuota.Saldo', etiqueta: 'Lo que falta pagar de la cuota', ejemplo: '287.50' },
        { clave: 'Cuota.Monto', etiqueta: 'Monto completo de la cuota', ejemplo: '287.50' },
        { clave: 'Cuota.Numero', etiqueta: 'Número de la cuota', ejemplo: '2' },
        { clave: 'Prestamo.NumeroCuotas', etiqueta: 'Total de cuotas', ejemplo: '4' },
        { clave: 'Prestamo.SaldoTotal', etiqueta: 'Deuda total del préstamo', ejemplo: '862.50' },
        { clave: 'DiasAtraso', etiqueta: 'Días de atraso', ejemplo: String(Math.max(0, -dias)) },
      ],
    },
  ];
}
