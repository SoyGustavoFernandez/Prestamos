import { DatePipe } from '@angular/common';
import { HttpClient } from '@angular/common/http';
import { Component, computed, inject, signal } from '@angular/core';
import { FormControl, FormGroup, ReactiveFormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatInputModule } from '@angular/material/input';

import { leerError } from '../../core/api/errores';
import { Notificar } from '../../shared/notificar';
import { recurso } from '../../shared/recurso';
import { EstadoCarga } from '../../shared/ui';

interface Cuenta {
  id: string;
  negocio: string;
  propietario: string;
  correo: string;
  creadoEn: string;
  ultimoIngresoEn: string | null;
  plan: 'Gratis' | 'Pago';
  planHasta: string | null;
  clientes: number;
  prestamos: number;
  prestamosActivos: number;
  contratos: number;
  exportaciones: number;
}

interface Limites {
  prestamosActivos: number;
  contratos: number;
  exportacionesMes: number;
  diasResumen: number;
  cobradores: number;
  clientes: number;
}

interface Panel {
  cuentas: Cuenta[];
  limites: Limites;
  precios: { precioMensual: number; precioAnual: number; yape: string; whatsapp: string };
}

import { QrYape } from './qr-yape';

/** Panel del dueño del sistema: solo cantidades por cuenta, nunca los datos de sus clientes. */
@Component({
  selector: 'app-panel-dueno',
  imports: [QrYape, DatePipe, ReactiveFormsModule, MatButtonModule, MatInputModule, EstadoCarga],
  template: `
    <div class="pagina">
      <h1>Panel del dueño</h1>
      <app-estado-carga [cargando]="datos.cargando()" [error]="datos.error()" (reintentar)="datos.recargar()" />
      @if (datos.datos(); as d) {
        <dl class="cifras">
          @for (t of totales(); track t.nombre) {
            <div><dt>{{ t.nombre }}</dt><dd>{{ t.valor }}</dd></div>
          }
        </dl>

        <h2>Cuentas registradas</h2>
        <ul class="cuentas">
          @for (c of d.cuentas; track c.id) {
            <li class="tarjeta" data-testid="dueno-cuenta">
              <div class="cabecera">
                <div>
                  <strong>{{ c.negocio }}</strong>
                  <p>{{ c.propietario }} · {{ c.correo }}</p>
                </div>
                <span class="chip" [class.chip-pagado]="c.plan === 'Pago'" [class.chip-neutro]="c.plan === 'Gratis'">
                  {{ c.plan === 'Pago' ? 'De pago' : 'Gratis' }}
                </span>
              </div>
              <p>
                Alta {{ c.creadoEn | date: 'dd/MM/yyyy' }} · Último ingreso {{ (c.ultimoIngresoEn | date: 'dd/MM/yyyy HH:mm') ?? '—' }}
              </p>
              <p>
                <strong>{{ c.clientes }}</strong> clientes · <strong>{{ c.prestamos }}</strong> préstamos
                ({{ c.prestamosActivos }} activos) · {{ c.contratos }} contratos · {{ c.exportaciones }} exportaciones
              </p>
              <div class="acciones">
                @if (c.plan === 'Pago') {
                  <span>Hasta {{ c.planHasta ? (c.planHasta | date: 'dd/MM/yyyy') : 'sin vencimiento' }}</span>
                }
                <button mat-stroked-button type="button" data-testid="dueno-activar-mes" (click)="activar(c, 1)">
                  {{ c.plan === 'Pago' ? 'Sumar' : 'Activar' }} 1 mes · S/ {{ d.precios.precioMensual }}
                </button>
                <button mat-button type="button" data-testid="dueno-activar-anio" (click)="activar(c, 12)">
                  {{ c.plan === 'Pago' ? 'Sumar' : 'Activar' }} 1 año · S/ {{ d.precios.precioAnual }}
                </button>
                @if (c.plan === 'Pago') {
                  <button mat-button type="button" data-testid="dueno-gratis" (click)="cambiarPlan(c, 'Gratis', null)">Volver a gratis</button>
                }
              </div>
            </li>
          }
        </ul>

        <section class="tarjeta">
          <h2>Precios y cobro</h2>
          <p>Los negocios lo ven en «Planes». Active el plan después de recibir el pago: aquí no se cobra solo.</p>
          <form class="formulario" [formGroup]="precios" (ngSubmit)="guardarPrecios()">
            <mat-form-field>
              <mat-label>Precio mensual (S/)</mat-label>
              <input matInput type="number" min="1" formControlName="precioMensual" data-testid="precio-mensual" />
            </mat-form-field>
            <mat-form-field>
              <mat-label>Precio anual (S/)</mat-label>
              <input matInput type="number" min="1" formControlName="precioAnual" data-testid="precio-anual" />
            </mat-form-field>
            <mat-form-field>
              <mat-label>Número de Yape</mat-label>
              <input matInput inputmode="tel" formControlName="yape" data-testid="precio-yape" />
            </mat-form-field>
            <mat-form-field>
              <mat-label>WhatsApp de contacto</mat-label>
              <input matInput inputmode="tel" formControlName="whatsapp" data-testid="precio-whatsapp" />
            </mat-form-field>
            <div class="completo"><button mat-flat-button type="submit" data-testid="dueno-guardar-precios">Guardar precios</button></div>
          </form>
        </section>

        <app-qr-yape />

        <section class="tarjeta">
          <h2>Límites del plan gratuito</h2>
          <p>999999 significa sin límite. Sugeridos para producción: 20 clientes, 15 préstamos, 10 contratos, 3 exportaciones, 14 días de resumen y 1 cobrador.</p>
          <form class="formulario" [formGroup]="limites" (ngSubmit)="guardarLimites()">
            @for (campo of campos; track campo.nombre) {
              <mat-form-field>
                <mat-label>{{ campo.etiqueta }}</mat-label>
                <input matInput type="number" min="0" max="999999" [formControlName]="campo.nombre" [attr.data-testid]="'limite-' + campo.nombre" />
              </mat-form-field>
            }
            <div class="completo"><button mat-flat-button type="submit" data-testid="dueno-guardar-limites">Guardar límites</button></div>
          </form>
        </section>
      }
    </div>
  `,
  styles: `
    .cuentas {
      display: grid;
      gap: 12px;
      margin: 0;
      padding: 0;
      list-style: none;
    }
  `,
})
export class PanelDueno {
  private readonly http = inject(HttpClient);
  private readonly notificar = inject(Notificar);
  protected readonly campos = [
    { nombre: 'clientes', etiqueta: 'Clientes activos' },
    { nombre: 'prestamosActivos', etiqueta: 'Préstamos activos' },
    { nombre: 'contratos', etiqueta: 'Contratos en PDF' },
    { nombre: 'exportacionesMes', etiqueta: 'Exportaciones al mes' },
    { nombre: 'diasResumen', etiqueta: 'Días de resumen por correo' },
    { nombre: 'cobradores', etiqueta: 'Cobradores' },
  ] as const;
  protected readonly limites = new FormGroup({
    prestamosActivos: new FormControl(0, { nonNullable: true }),
    contratos: new FormControl(0, { nonNullable: true }),
    exportacionesMes: new FormControl(0, { nonNullable: true }),
    diasResumen: new FormControl(0, { nonNullable: true }),
    cobradores: new FormControl(0, { nonNullable: true }),
    clientes: new FormControl(0, { nonNullable: true }),
  });
  protected readonly precios = new FormGroup({
    precioMensual: new FormControl(0, { nonNullable: true }),
    precioAnual: new FormControl(0, { nonNullable: true }),
    yape: new FormControl('', { nonNullable: true }),
    whatsapp: new FormControl('', { nonNullable: true }),
  });
  private readonly cargado = signal(false);
  protected readonly datos = recurso(() => this.http.get<Panel>('/api/v1/dueno/panel'));
  protected readonly totales = computed(() => {
    const d = this.datos.datos();
    if (!d) return [];
    if (!this.cargado()) {
      this.limites.patchValue(d.limites, { emitEvent: false });
      this.precios.patchValue(d.precios, { emitEvent: false });
    }
    const suma = (f: (c: Cuenta) => number) => d.cuentas.reduce((total, c) => total + f(c), 0);
    return [
      { nombre: 'Cuentas', valor: d.cuentas.length },
      { nombre: 'En plan de pago', valor: d.cuentas.filter((c) => c.plan === 'Pago').length },
      { nombre: 'Clientes registrados', valor: suma((c) => c.clientes) },
      { nombre: 'Préstamos', valor: suma((c) => c.prestamos) },
      { nombre: 'Préstamos activos', valor: suma((c) => c.prestamosActivos) },
      { nombre: 'Contratos', valor: suma((c) => c.contratos) },
    ];
  });

  constructor() {
    this.datos.recargar();
  }

  /** Si el plan sigue vigente, el tiempo se suma a la fecha de vencimiento. */
  protected activar(c: Cuenta, meses: number) {
    const hoy = new Date();
    const vence = c.plan === 'Pago' && c.planHasta ? new Date(`${c.planHasta}T00:00:00`) : null;
    const f = vence && vence > hoy ? vence : hoy;
    f.setMonth(f.getMonth() + meses);
    const dos = (n: number) => String(n).padStart(2, '0');
    this.cambiarPlan(c, 'Pago', `${f.getFullYear()}-${dos(f.getMonth() + 1)}-${dos(f.getDate())}`);
  }

  protected guardarPrecios() {
    this.cargado.set(true);
    this.http.put<void>('/api/v1/dueno/precios', this.precios.getRawValue()).subscribe({
      next: () => {
        this.notificar.mostrar('Precios guardados.');
        this.datos.recargar();
      },
      error: (e) => this.notificar.mostrar(leerError(e).mensaje),
    });
  }

  protected cambiarPlan(c: Cuenta, plan: 'Gratis' | 'Pago', hasta: string | null) {
    this.http.put<void>(`/api/v1/dueno/cuentas/${c.id}/plan`, { plan, hasta }).subscribe({
      next: () => {
        this.notificar.mostrar(`${c.negocio}: plan actualizado.`);
        this.datos.recargar();
      },
      error: (e) => this.notificar.mostrar(leerError(e).mensaje),
    });
  }

  protected guardarLimites() {
    this.cargado.set(true);
    this.http.put<void>('/api/v1/dueno/limites', this.limites.getRawValue()).subscribe({
      next: () => this.notificar.mostrar('Límites guardados.'),
      error: (e) => this.notificar.mostrar(leerError(e).mensaje),
    });
  }
}
