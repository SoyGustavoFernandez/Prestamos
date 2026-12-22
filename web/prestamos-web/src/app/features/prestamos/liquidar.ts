import { Component, inject, input, OnInit, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormControl, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatDatepicker, MatDatepickerInput, MatDatepickerToggle } from '@angular/material/datepicker';
import { MatInputModule } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';
import { RouterLink } from '@angular/router';
import { catchError, EMPTY, merge, Subject, switchMap } from 'rxjs';

import { ApiService } from '../../core/api/api.service';
import { CalculoInteres, LiquidacionVistaPrevia, MedioPago } from '../../core/api/models';
import { ConfigService } from '../../core/config.service';
import { aFecha, aIso } from '../../shared/fechas';
import { aplicarErrores, mensajeError } from '../../shared/formularios';
import { FechaPipe } from '../../shared/pipes/fecha.pipe';
import { MonedaPipe } from '../../shared/pipes/moneda.pipe';
import { Aviso, EstadoCarga } from '../../shared/ui';
import { operacion } from './operacion';

/** Pago total anticipado de un préstamo con capital al final (RN-15). */
@Component({
  selector: 'app-liquidar',
  imports: [ReactiveFormsModule, RouterLink, MatButtonModule, MatDatepicker, MatDatepickerInput, MatDatepickerToggle, MatInputModule, MatSelectModule, FechaPipe, MonedaPipe, Aviso, EstadoCarga],
  template: `
    <div class="pagina estrecha">
      <h1>Pagar todo hoy</h1>
      <app-estado-carga [cargando]="op.cargando()" [error]="op.errorCarga()" (reintentar)="cargar()" />
      @if (op.prestamo(); as p) {
        <p><strong>{{ p.cliente.nombreCompleto }}</strong> · {{ p.codigo }}</p>
        <app-aviso [mensajes]="op.mensajes()" />
        @if (p.acciones.puedeLiquidar) {
          <form class="formulario" [formGroup]="form" (ngSubmit)="confirmar()" novalidate>
            <mat-form-field class="completo">
              <mat-label>Interés de este mes</mat-label>
              <mat-select formControlName="calculoInteres" data-testid="liquidacion-calculo">
                <mat-option value="MesCompleto">El mes completo</mat-option>
                <mat-option value="PorDias">Solo los días que pasaron</mat-option>
              </mat-select>
            </mat-form-field>
            <mat-form-field>
              <mat-label>Fecha de pago</mat-label>
              <input matInput formControlName="fechaPago" data-testid="liquidacion-fecha" [matDatepicker]="pago" [min]="minima()" [max]="hoy()" />
              <mat-datepicker-toggle matIconSuffix [for]="pago" />
              <mat-datepicker #pago />
              <mat-error>{{ error(form.controls.fechaPago) }}</mat-error>
            </mat-form-field>
            <mat-form-field>
              <mat-label>Medio</mat-label>
              <mat-select formControlName="medio" data-testid="liquidacion-medio">
                @for (m of medios; track m) { <mat-option [value]="m">{{ m }}</mat-option> }
              </mat-select>
            </mat-form-field>
            <mat-form-field class="completo">
              <mat-label>Nota (opcional)</mat-label>
              <input matInput formControlName="nota" maxlength="500" data-testid="liquidacion-nota" />
              <mat-error>{{ error(form.controls.nota) }}</mat-error>
            </mat-form-field>
            @if (previa(); as v) {
              <dl class="cifras completo" aria-live="polite">
                <div data-testid="liquidacion-vencido"><dt>Atrasado</dt><dd>{{ v.saldoVencido | moneda }}</dd></div>
                <div data-testid="liquidacion-interes-mes"><dt>Interés de este mes</dt><dd>{{ v.interesMes | moneda }}</dd></div>
                <div data-testid="liquidacion-capital"><dt>Capital</dt><dd>{{ v.capital | moneda }}</dd></div>
                @if (v.interesAdelantado > 0) {
                  <div data-testid="liquidacion-adelantado"><dt>Descuento por adelantos</dt><dd>−{{ v.interesAdelantado | moneda }}</dd></div>
                }
                <div data-testid="liquidacion-monto"><dt>Total a cobrar</dt><dd><strong>{{ v.monto | moneda }}</strong></dd></div>
                <div data-testid="liquidacion-perdonado"><dt>Interés que perdona</dt><dd>{{ v.interesPerdonado | moneda }}</dd></div>
              </dl>
              @if (form.controls.calculoInteres.value === 'PorDias' && v.periodoDesde && v.periodoHasta) {
                <p class="completo" data-testid="liquidacion-dias">
                  Van {{ v.diasTranscurridos }} de {{ v.diasPeriodo }} días (del {{ v.periodoDesde | fecha }} al {{ v.periodoHasta | fecha }}).
                </p>
              }
            }
            <div class="acciones completo">
              <button mat-flat-button type="submit" data-testid="liquidacion-confirmar" [disabled]="op.ocupado() || !previa()">
                Confirmar pago total
              </button>
              <a mat-button [routerLink]="['/prestamos', p.id]">Cancelar</a>
            </div>
          </form>
        } @else {
          <a mat-stroked-button [routerLink]="['/prestamos', p.id]">Ver préstamo</a>
        }
      }
    </div>
  `,
})
export class Liquidar implements OnInit {
  private readonly api = inject(ApiService);
  private readonly config = inject(ConfigService);
  readonly id = input.required<string>();
  protected readonly op = operacion(() => this.id());
  protected readonly error = mensajeError;
  protected readonly medios: MedioPago[] = ['Efectivo', 'Yape', 'Plin', 'Transferencia', 'Otro'];
  protected readonly previa = signal<LiquidacionVistaPrevia | null>(null);
  protected readonly hoy = signal<Date | null>(null);
  protected readonly minima = signal<Date | null>(null);
  protected readonly form = new FormGroup({
    calculoInteres: new FormControl<CalculoInteres>('MesCompleto', { nonNullable: true }),
    fechaPago: new FormControl<Date | null>(null, Validators.required),
    medio: new FormControl<MedioPago>('Efectivo', { nonNullable: true }),
    nota: new FormControl('', { nonNullable: true, validators: [Validators.maxLength(500)] }),
  });
  private readonly pedidos = new Subject<void>();

  constructor() {
    // Solo se muestra la respuesta del último pedido: el monto en pantalla es el que se confirma.
    this.pedidos
      .pipe(
        switchMap(() => {
          this.previa.set(null);
          this.op.mensajes.set([]);
          const fecha = this.form.controls.fechaPago.value;
          if (!fecha || Number.isNaN(fecha.getTime())) return EMPTY;
          return this.api
            .vistaPreviaLiquidacion(this.id(), aIso(fecha), this.form.controls.calculoInteres.value)
            .pipe(
              catchError((e) => {
                this.op.fallar(e, (error) => aplicarErrores(this.form, error));
                return EMPTY;
              }),
            );
        }),
        takeUntilDestroyed(),
      )
      .subscribe((v) => this.previa.set(v));
    const { fechaPago, calculoInteres } = this.form.controls;
    merge(fechaPago.valueChanges, calculoInteres.valueChanges)
      .pipe(takeUntilDestroyed())
      .subscribe(() => this.pedidos.next());
  }

  ngOnInit() {
    this.cargar();
  }

  protected cargar() {
    this.op.cargar((p) => {
      const preparar = () => {
        const hoy = aFecha(this.config.hoy());
        this.hoy.set(hoy);
        this.minima.set(aFecha(p.fechaEntrega));
        this.form.controls.fechaPago.setValue(hoy);
      };
      this.config.obtener().subscribe({ next: preparar, error: preparar });
    });
  }

  protected confirmar() {
    const p = this.op.prestamo();
    this.form.markAllAsTouched();
    if (!p || !this.previa() || this.form.invalid || this.op.ocupado()) return;
    const v = this.form.getRawValue();
    this.op.ocupado.set(true);
    this.op.mensajes.set([]);
    this.api
      .liquidar(p.id, {
        idempotencyKey: this.op.clave,
        version: p.version,
        fechaPago: aIso(v.fechaPago!),
        medio: v.medio,
        nota: v.nota.trim() || null,
        calculoInteres: v.calculoInteres,
      })
      .subscribe({
        next: () => this.op.terminar('Préstamo pagado por completo.', ['/prestamos', p.id]),
        error: (e) => this.op.fallar(e, (error) => aplicarErrores(this.form, error)),
      });
  }
}
