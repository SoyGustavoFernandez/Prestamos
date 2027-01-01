/** Tipos del contrato `/api/v1` (docs/contrato-api.md). */
export type Uuid = string;
/** `yyyy-MM-dd`, fecha de negocio sin zona horaria. */
export type Fecha = string;
/** ISO 8601 UTC. */
export type FechaHora = string;

export type Modalidad = 'Diario' | 'Semanal' | 'Mensual' | 'FechaLibre';
export type ReglaMensual = 'DiaFijo' | 'FinDeMes';
export type TipoInteres = 'Tasa' | 'SinInteres' | 'Manual';
/** `AlFinal`: cada mes solo interés y en la última cuota interés más todo el capital (RN-15). */
export type FormaPagoCapital = 'Repartido' | 'AlFinal';
export type EstadoPrestamo = 'Activo' | 'Prorrogado' | 'Cancelado' | 'Renovado' | 'Anulado';
export type EstadoCuota = 'Pendiente' | 'Parcial' | 'Pagada' | 'Prorrogada' | 'Anulada';
export type MedioPago = 'Efectivo' | 'Yape' | 'Plin' | 'Transferencia' | 'Otro' | 'LiquidacionRenovacion';
export type TipoPago = 'Normal' | 'SoloInteres' | 'LiquidacionRenovacion' | 'LiquidacionAnticipada';
export type CalculoInteres = 'MesCompleto' | 'PorDias';
export type TipoMensaje = 'ProximoAVencer' | 'VenceHoy' | 'Vencido';

export interface Paginado<T> {
  items: T[];
  page: number;
  pageSize: number;
  total: number;
}

export interface Usuario {
  id: Uuid;
  email: string;
  nombre: string;
  rol: string;
  tenantId: Uuid;
  tenantNombre: string;
  esDueno?: boolean;
}

export interface AuthResponse {
  accessToken: string;
  expiraEn: FechaHora;
  usuario: Usuario;
}

export interface Acceso {
  googleClientId: string | null;
  conContrasena: boolean;
  recuperacion: boolean;
}

export interface Registro {
  nombreNegocio: string;
  nombre: string;
  email: string;
  password: string;
  aceptaTerminos: boolean;
}

export interface Configuracion {
  nombreNegocio: string;
  tasasDisponibles: number[];
  pasoRedondeo: number;
  zonaHoraria: string;
  periodoProrrogaFechaLibreMeses: number;
  diasAvisoPrevio: number;
  prestamistaNombre: string | null;
  prestamistaDni: string | null;
  prestamistaDireccion: string | null;
}

export interface PlantillaMensaje {
  tipo: TipoMensaje;
  contenido: string;
  esPredeterminada: boolean;
}

export interface PlantillaContrato {
  version: number;
  contenido: string;
  actualizadaEn: FechaHora;
  marcadores: { marcador: string; descripcion: string }[];
}

export interface VersionPlantilla {
  version: number;
  creadaEn: FechaHora;
  activa: boolean;
}

export interface ClienteInput {
  nombres: string;
  apellidos: string;
  dni: string | null;
  telefono: string;
  direccion: string | null;
  referencia: string | null;
  notas: string | null;
}

export interface Cliente extends ClienteInput {
  id: Uuid;
  nombreCompleto: string;
  activo: boolean;
  creadoEn: FechaHora;
}

export interface ClienteResumen {
  id: Uuid;
  nombres: string;
  apellidos: string;
  nombreCompleto: string;
  dni: string | null;
  telefono: string;
  activo: boolean;
  prestamosVigentes: number;
  saldoPendiente: number;
  estaAtrasado: boolean;
}

export interface ClienteDetalle extends Cliente {
  totales: {
    prestamosVigentes: number;
    prestamosTotales: number;
    saldoPendiente: number;
    capitalPendiente: number;
    montoVencido: number;
  };
  prestamos: PrestamoResumen[];
}

export interface CondicionesPrestamo {
  capital: number;
  tipoInteres: TipoInteres;
  tasaInteres: number | null;
  totalManual: number | null;
  modalidad: Modalidad;
  reglaMensual: ReglaMensual | null;
  diaPagoMensual: number | null;
  numeroCuotas: number;
  montoCuotaManual: number | null;
  formaPagoCapital: FormaPagoCapital;
  fechaEntrega: Fecha;
  fechaPrimeraCuota: Fecha | null;
  notas: string | null;
}

export interface CuotaPreview {
  numero: number;
  fechaVencimiento: Fecha;
  monto: number;
  montoCapital: number;
  montoInteres: number;
}

export interface CronogramaPreview {
  capital: number;
  interesTotal: number;
  total: number;
  pasoRedondeo: number;
  numeroCuotas: number;
  montoCuota: number;
  montoUltimaCuota: number;
  fechaPrimeraCuota: Fecha;
  fechaUltimaCuota: Fecha;
  efectivoEntregado: number;
  esPagoUnico: boolean;
  cuotas: CuotaPreview[];
}

export interface PrestamoResumen {
  id: Uuid;
  codigo: string;
  clienteId: Uuid;
  clienteNombre: string;
  capital: number;
  total: number;
  saldoPendiente: number;
  modalidad: Modalidad;
  estado: EstadoPrestamo;
  fechaEntrega: Fecha;
  proximoVencimiento: Fecha | null;
  cuotasPagadas: number;
  totalCuotas: number;
  estaAtrasado: boolean;
  diasAtraso: number;
  montoVencido: number;
}

export interface Cuota {
  id: Uuid;
  numero: number;
  fechaVencimiento: Fecha;
  fechaVencimientoOriginal: Fecha;
  monto: number;
  montoCapital: number;
  montoInteres: number;
  pagadoCapital: number;
  pagadoInteres: number;
  interesCondonado: number;
  saldo: number;
  estado: EstadoCuota;
  fechaPagoCompleto: Fecha | null;
  vencida: boolean;
  diasAtraso: number;
}

export interface Pago {
  id: Uuid;
  fechaPago: Fecha;
  monto: number;
  medio: MedioPago;
  tipo: TipoPago;
  nota: string | null;
  anulado: boolean;
  motivoAnulacion: string | null;
  anuladoEn: FechaHora | null;
  creadoEn: FechaHora;
  puedeAnular: boolean;
  interesCondonado: number;
  aplicaciones: {
    cuotaId: Uuid;
    numeroCuota: number;
    montoInteres: number;
    montoCapital: number;
    interesCondonado: number;
  }[];
}

export interface Evento {
  id: Uuid;
  tipo: string;
  fecha: FechaHora;
  descripcion: string;
}

export interface Contrato {
  tienePdfGenerado: boolean;
  plantillaVersionUsada: number | null;
  generadoEn: FechaHora | null;
  tieneArchivoFirmado: boolean;
  archivoFirmadoTipo: string | null;
  adjuntadoEn: FechaHora | null;
}

export interface PrestamoDetalle {
  id: Uuid;
  codigo: string;
  version: string;
  estado: EstadoPrestamo;
  creadoEn: FechaHora;
  cliente: { id: Uuid; nombreCompleto: string; dni: string | null; telefono: string };
  capital: number;
  tipoInteres: TipoInteres;
  tasaInteres: number | null;
  interesTotal: number;
  total: number;
  modalidad: Modalidad;
  reglaMensual: ReglaMensual | null;
  diaPagoMensual: number | null;
  formaPagoCapital: FormaPagoCapital;
  numeroCuotas: number;
  totalCuotas: number;
  montoCuotaManual: number | null;
  pasoRedondeo: number;
  fechaEntrega: Fecha;
  fechaPrimeraCuota: Fecha;
  efectivoEntregado: number;
  notas: string | null;
  numeroProrrogas: number;
  esPagoUnico: boolean;
  prestamoOrigenId: Uuid | null;
  prestamoRenovacionId: Uuid | null;
  saldoPendiente: number;
  capitalPendiente: number;
  interesPendiente: number;
  totalPagado: number;
  interesCobrado: number;
  interesCondonado: number;
  proximoVencimiento: Fecha | null;
  cuotasPagadas: number;
  estaAtrasado: boolean;
  diasAtraso: number;
  montoVencido: number;
  montoSugerido: number;
  acciones: {
    puedeRegistrarPago: boolean;
    puedeProrrogar: boolean;
    puedeRenovar: boolean;
    puedeAnular: boolean;
    puedeLiquidar: boolean;
  };
  cuotas: Cuota[];
  pagos: Pago[];
  eventos: Evento[];
  contrato: Contrato | null;
}

export interface PagoVistaPrevia {
  monto: number;
  saldoAntes: number;
  saldoDespues: number;
  cancelaPrestamo: boolean;
  aplicaciones: {
    cuotaId: Uuid;
    numero: number;
    fechaVencimiento: Fecha;
    saldoAntes: number;
    montoInteres: number;
    montoCapital: number;
    saldoDespues: number;
    estadoResultante: EstadoCuota;
  }[];
}

export interface PagoNuevo {
  idempotencyKey: Uuid;
  version: string;
  monto: number;
  fechaPago: Fecha;
  medio: MedioPago;
  nota: string | null;
}

export interface ProrrogaNueva {
  idempotencyKey: Uuid;
  version: string;
  fechaPago: Fecha;
  medio: MedioPago;
  nota: string | null;
  nuevaFechaVencimiento?: Fecha;
}

export interface ProrrogaVistaPrevia {
  monto: number;
  cuotaActual: { cuotaId: Uuid; numero: number; fechaVencimiento: Fecha };
  nuevaCuota: CuotaPreview;
  fechaEditable: boolean;
}

export interface LiquidacionVistaPrevia {
  saldoVencido: number;
  interesMes: number;
  capital: number;
  interesAdelantado: number;
  monto: number;
  interesPerdonado: number;
  periodoDesde: Fecha | null;
  periodoHasta: Fecha | null;
  diasTranscurridos: number;
  diasPeriodo: number;
}

export interface LiquidacionNueva {
  idempotencyKey: Uuid;
  version: string;
  fechaPago: Fecha;
  medio: MedioPago;
  nota: string | null;
  calculoInteres: CalculoInteres;
}

export interface RenovacionVistaPrevia {
  saldoADescontar: number;
  efectivoEntregado: number;
  cronograma: CronogramaPreview;
}

export interface Recordatorio {
  tipo: TipoMensaje;
  mensaje: string;
  telefono: string;
  url: string;
}

export interface Totales {
  porCobrarHoy: number;
  totalVencido: number;
  cobradoHoy: number;
  capitalEnLaCalle: number;
}

export interface ItemCobro {
  prestamoId: Uuid;
  prestamoCodigo: string;
  cuotaId: Uuid;
  numeroCuota: number;
  totalCuotas: number;
  clienteId: Uuid;
  clienteNombre: string;
  fechaVencimiento: Fecha;
  monto: number;
  saldo: number;
  diasAtraso: number;
  estadoCuota: EstadoCuota;
}

export interface Tablero {
  fecha: Fecha;
  totales: Totales;
  vencidos: ItemCobro[];
  hoy: ItemCobro[];
  proximos: ItemCobro[];
}

export interface TokenApi {
  id: Uuid;
  nombre: string;
  prefijo: string;
  creadoEn: FechaHora;
  ultimoUsoEn: FechaHora | null;
  revocadoEn: FechaHora | null;
}

export interface FiltroPrestamos {
  estado?: EstadoPrestamo[];
  modalidad?: Modalidad | null;
  atrasado?: boolean | null;
  codigo?: string | null;
  page: number;
  pageSize: number;
}
