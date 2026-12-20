import { Component, inject, input, OnInit, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { ReactiveFormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { RouterLink } from '@angular/router';

import { ApiService } from '../../core/api/api.service';
import { ErrorApi } from '../../core/api/errores';
import { RenovacionVistaPrevia } from '../../core/api/models';
import { ConfigService } from '../../core/config.service';
import { aFecha } from '../../shared/fechas';
import { aplicarErrores } from '../../shared/formularios';
import { MonedaPipe, formatearMoneda } from '../../shared/pipes/moneda.pipe';
import { recurso } from '../../shared/recurso';
import { Aviso, EstadoCarga } from '../../shared/ui';
import { aCondiciones, crearFormCondiciones, enlazarCondiciones } from './condiciones';
import { CondicionesCampos } from './condiciones-campos';
import { CronogramaVista } from './cronograma';
import { operacion } from './operacion';

@Component({
  selector: 'app-renovar',
  imports: [ReactiveFormsModule, RouterLink, MatButtonModule, MonedaPipe, Aviso, EstadoCarga, CondicionesCampos, CronogramaVista],
  template: `
    <div class="pagina">
      <h1>Renovar préstamo</h1>
      <app-estado-carga [cargando]="op.cargando() || config.cargando()" [error]="op.errorCarga() || config.error()" (reintentar)="cargar()" />
      @if (op.prestamo(); as p) {
        @if (config.datos(); as cfg) {
          <p>
            <strong>{{ p.cliente.nombreCompleto }}</strong> · {{ p.codigo }}<br />
            Saldo pendiente que se descontará: <span data-testid="renovacion-saldo">{{ p.saldoPendiente | moneda }}</span>
          </p>
          <form class="pagina" [formGroup]="form" (ngSubmit)="previsualizar()" novalidate>
            <app-condiciones-campos [form]="form" [tasas]="cfg.tasasDisponibles" />
            <app-aviso [mensajes]="op.mensajes()" />
            <div class="acciones">
              <button mat-stroked-button type="submit" data-testid="renovacion-previsualizar" [disabled]="op.ocupado()">Ver resultado</button>
              <a mat-button [routerLink]="['/prestamos', p.id]">Cancelar</a>
            </div>
          </form>
          @if (previa(); as v) {
            <section class="tarjeta" aria-live="polite">
              <dl class="cifras">
                <div data-testid="renovacion-descuento"><dt>Saldo descontado</dt><dd>{{ v.saldoADescontar | moneda }}</dd></div>
                <div data-testid="renovacion-efectivo"><dt>Efectivo a entregar</dt><dd>{{ v.efectivoEntregado | moneda }}</dd></div>
              </dl>
            </section>
            <app-cronograma-vista [cronograma]="v.cronograma" />
            <div class="acciones">
              <button mat-flat-button type="button" data-testid="renovacion-confirmar" [disabled]="op.ocupado()" (click)="confirmar()">
                Confirmar renovación y entregar {{ v.efectivoEntregado | moneda }}
              </button>
            </div>
          }
        }
      }
    </div>
  `,
})
export class Renovar implements OnInit {
  private readonly api = inject(ApiService);
  private readonly configuracion = inject(ConfigService);
  readonly id = input.required<string>();
  protected readonly op = operacion(() => this.id());
  protected readonly config = recurso(() => this.configuracion.obtener());
  protected readonly previa = signal<RenovacionVistaPrevia | null>(null);
  protected readonly form = crearFormCondiciones(this.configuracion.hoy());

  constructor() {
    enlazarCondiciones(this.form);
    this.form.valueChanges.pipe(takeUntilDestroyed()).subscribe(() => this.previa.set(null));
  }

  ngOnInit() {
    this.cargar();
  }

  protected cargar() {
    this.config.recargar();
    this.op.cargar();
    // La zona horaria define "hoy", que es la fecha de entrega por defecto.
    this.configuracion.obtener().subscribe({
      next: () => this.form.controls.fechaEntrega.setValue(aFecha(this.configuracion.hoy())),
      error: () => undefined,
    });
  }

  protected previsualizar() {
    this.form.markAllAsTouched();
    if (this.form.invalid || this.op.ocupado()) return;
    this.op.ocupado.set(true);
    this.op.mensajes.set([]);
    this.api.vistaPreviaRenovacion(this.id(), aCondiciones(this.form)).subscribe({
      next: (v) => {
        this.op.ocupado.set(false);
        this.previa.set(v);
      },
      error: (e) => this.fallar(e),
    });
  }

  protected confirmar() {
    const p = this.op.prestamo();
    if (!p || !this.previa() || this.form.invalid || this.op.ocupado()) return;
    this.op.ocupado.set(true);
    this.api.renovar(p.id, this.op.clave, p.version, aCondiciones(this.form)).subscribe({
      next: (r) =>
        this.op.terminar(`Renovado como ${r.prestamoNuevo.codigo}.`, [
          '/prestamos',
          r.prestamoNuevo.id,
        ]),
      error: (e) => this.fallar(e),
    });
  }

  private fallar(e: unknown) {
    this.op.fallar(e, (error: ErrorApi) => {
      const mensajes = aplicarErrores(this.form, error);
      const saldo = error.extra['saldoADescontar'];
      return typeof saldo === 'number'
        ? [...mensajes, `Saldo a descontar: ${formatearMoneda(saldo)}.`]
        : mensajes;
    });
  }
}
