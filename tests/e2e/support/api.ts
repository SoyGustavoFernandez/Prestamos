import { APIRequestContext, APIResponse, expect, request } from '@playwright/test';
import { randomUUID } from 'node:crypto';
import { hoy } from './fechas';

export const BASE = process.env.E2E_BASE_URL ?? 'http://127.0.0.1:4280';

export interface Cuenta {
  email: string;
  password: string;
  nombreNegocio: string;
  token: string;
  api: Api;
}

let contador = 0;
export const unico = () => `${Date.now().toString(36)}${(contador++).toString(36)}${Math.random().toString(36).slice(2, 6)}`;

export const telefonoUnico = () => '9' + String(Math.floor(Math.random() * 1e8)).padStart(8, '0');
export const dniUnico = () => String(Math.floor(10_000_000 + Math.random() * 89_999_999));

type Metodo = 'get' | 'post' | 'put' | 'delete';

export class Api {
  constructor(public readonly ctx: APIRequestContext, public readonly token: string | null) {}

  private cab(): Record<string, string> {
    return this.token ? { Authorization: `Bearer ${this.token}` } : {};
  }

  async crudo(metodo: Metodo, ruta: string, data?: unknown): Promise<APIResponse> {
    return this.ctx[metodo](`/api/v1${ruta}`, { headers: this.cab(), data: data as object | undefined });
  }

  async ok<T = any>(metodo: Metodo, ruta: string, data?: unknown): Promise<T> {
    const r = await this.crudo(metodo, ruta, data);
    const texto = await r.text();
    expect(r.ok(), `${metodo.toUpperCase()} ${ruta} → ${r.status()} ${texto}`).toBeTruthy();
    return texto ? JSON.parse(texto) : (undefined as T);
  }

  cliente(extra: Record<string, unknown> = {}) {
    const n = unico();
    return this.ok('post', '/clientes', {
      nombres: `Ana ${n}`,
      apellidos: 'Prueba Ficticia',
      telefono: telefonoUnico(),
      ...extra,
    });
  }

  /** Crea un préstamo; `cond` completa o sobreescribe las condiciones por defecto. */
  prestamo(clienteId: string, cond: Record<string, unknown>) {
    return this.ok('post', '/prestamos', { clienteId, ...base(cond) });
  }

  detalle(id: string) {
    return this.ok('get', `/prestamos/${id}`);
  }

  pagar(p: { id: string; version: string }, monto: number, extra: Record<string, unknown> = {}) {
    return this.ok('post', `/prestamos/${p.id}/pagos`, {
      idempotencyKey: randomUUID(),
      version: p.version,
      monto,
      medio: 'Efectivo',
      fechaPago: hoy(),
      ...extra,
    });
  }
}

/** Condiciones por defecto: Diario, capital 300 sin interés, 10 cuotas. `fechaEntrega` es obligatoria. */
function base(cond: Record<string, unknown>) {
  return {
    capital: 300,
    tipoInteres: 'SinInteres',
    tasaInteres: null,
    totalManual: null,
    modalidad: 'Diario',
    reglaMensual: null,
    diaPagoMensual: null,
    numeroCuotas: 10,
    montoCuotaManual: null,
    formaPagoCapital: 'Repartido',
    fechaPrimeraCuota: null,
    notas: null,
    ...cond,
  };
}

export async function nuevoContexto(): Promise<APIRequestContext> {
  return request.newContext({ baseURL: BASE });
}

/** Registra un tenant nuevo (reintenta si se alcanza el límite de registros por minuto). */
export async function registrar(ctx: APIRequestContext, sufijo = unico()): Promise<Cuenta> {
  const datos = {
    nombreNegocio: `Negocio ${sufijo}`,
    nombre: `Dueño ${sufijo}`,
    email: `e2e.${sufijo}@prestamos.test`,
    password: 'Clave-E2E-2026a',
    aceptaTerminos: true,
  };
  for (let intento = 0; intento < 12; intento++) {
    const r = await ctx.post('/api/v1/auth/registro', { data: datos });
    if (r.status() === 429) {
      const espera = Number(r.headers()['retry-after'] ?? '5');
      await new Promise((f) => setTimeout(f, Math.min(Math.max(espera, 1), 20) * 1000));
      continue;
    }
    expect(r.status(), await r.text()).toBe(201);
    const cuerpo = await r.json();
    return { email: datos.email, password: datos.password, nombreNegocio: datos.nombreNegocio, token: cuerpo.accessToken, api: new Api(ctx, cuerpo.accessToken) };
  }
  throw new Error('No se pudo registrar: límite de peticiones sostenido');
}
