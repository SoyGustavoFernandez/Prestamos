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
}

interface Panel {
  cuentas: Cuenta[];
  limites: Limites;
}

/** Panel del dueño del sistema: solo cantidades por cuenta, nunca los datos de sus clientes. */
@Component({
  selector: 'app-panel-dueno',
  imports: [DatePipe, ReactiveFormsModule, MatButtonModule, MatInputModule, EstadoCarga],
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
                @if (c.plan === 'Gratis') {
                  <button mat-stroked-button type="button" data-testid="dueno-activar-mes" (click)="cambiarPlan(c, 'Pago', 1)">Activar 1 mes</button>
                  <button mat-button type="button" (click)="cambiarPlan(c, 'Pago', 12)">Activar 1 año</button>
                } @else {
                  <span>Hasta {{ c.planHasta ? (c.planHasta | date: 'dd/MM/yyyy') : 'sin vencimiento' }}</span>
                  <button mat-stroked-button type="button" data-testid="dueno-gratis" (click)="cambiarPlan(c, 'Gratis', 0)">Volver a gratis</button>
                }
              </div>
            </li>
          }
        </ul>

        <section class="tarjeta">
          <h2>Límites del plan gratuito</h2>
          <p>999999 significa sin límite. Sugeridos para producción: 15 préstamos, 10 contratos, 3 exportaciones, 14 días de resumen y 1 cobrador.</p>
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
  });
  private readonly cargado = signal(false);
  protected readonly datos = recurso(() => this.http.get<Panel>('/api/v1/dueno/panel'));
  protected readonly totales = computed(() => {
    const d = this.datos.datos();
    if (!d) return [];
    if (!this.cargado()) this.limites.patchValue(d.limites, { emitEvent: false });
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

  protected cambiarPlan(c: Cuenta, plan: 'Gratis' | 'Pago', meses: number) {
    let hasta: string | null = null;
    if (plan === 'Pago') {
      const f = new Date();
      f.setMonth(f.getMonth() + meses);
      hasta = f.toISOString().slice(0, 10);
    }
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
