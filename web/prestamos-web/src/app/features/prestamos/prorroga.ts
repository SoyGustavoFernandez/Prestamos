import { Component, inject, input, OnInit, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormControl, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatDatepicker, MatDatepickerInput, MatDatepickerToggle } from '@angular/material/datepicker';
import { MatInputModule } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';
import { RouterLink } from '@angular/router';

import { ApiService } from '../../core/api/api.service';
import { MedioPago, ProrrogaVistaPrevia } from '../../core/api/models';
import { ConfigService } from '../../core/config.service';
import { aFecha, aIso } from '../../shared/fechas';
import { aplicarErrores, mensajeError } from '../../shared/formularios';
import { FechaPipe } from '../../shared/pipes/fecha.pipe';
import { MonedaPipe } from '../../shared/pipes/moneda.pipe';
import { Aviso, EstadoCarga } from '../../shared/ui';
import { operacion } from './operacion';

@Component({
  selector: 'app-prorroga',
  imports: [ReactiveFormsModule, RouterLink, MatButtonModule, MatDatepicker, MatDatepickerInput, MatDatepickerToggle, MatInputModule, MatSelectModule, FechaPipe, MonedaPipe, Aviso, EstadoCarga],
  template: `
    <div class="pagina estrecha">
      <h1>Pagar solo interés</h1>
      <app-estado-carga [cargando]="op.cargando()" [error]="op.errorCarga()" (reintentar)="cargar()" />
      @if (op.prestamo(); as p) {
        <p><strong>{{ p.cliente.nombreCompleto }}</strong> · {{ p.codigo }}</p>
        <app-aviso [mensajes]="op.mensajes()" />
        @if (previa(); as v) {
          <dl class="cifras">
            <div data-testid="prorroga-monto"><dt>Interés a cobrar</dt><dd>{{ v.monto | moneda }}</dd></div>
            <div><dt>Vencimiento actual</dt><dd>{{ v.cuotaActual.fechaVencimiento | fecha }}</dd></div>
            <div data-testid="prorroga-nueva-fecha"><dt>Nuevo vencimiento</dt><dd>{{ v.nuevaCuota.fechaVencimiento | fecha }}</dd></div>
            <div data-testid="prorroga-nueva-cuota"><dt>Nueva cuota</dt><dd>{{ v.nuevaCuota.monto | moneda }}</dd></div>
          </dl>
          <form class="formulario" [formGroup]="form" (ngSubmit)="confirmar()" novalidate>
            @if (v.fechaEditable) {
              <mat-form-field class="completo">
                <mat-label>Nuevo vencimiento</mat-label>
                <input matInput formControlName="nuevaFechaVencimiento" data-testid="prorroga-fecha-vencimiento" [matDatepicker]="vence" />
                <mat-datepicker-toggle matIconSuffix [for]="vence" />
                <mat-datepicker #vence />
                <mat-error>{{ error(form.controls.nuevaFechaVencimiento) }}</mat-error>
              </mat-form-field>
            }
            <mat-form-field>
              <mat-label>Fecha de pago</mat-label>
              <input matInput formControlName="fechaPago" data-testid="prorroga-fecha-pago" [matDatepicker]="pago" [min]="minima()" [max]="hoy()" />
              <mat-datepicker-toggle matIconSuffix [for]="pago" />
              <mat-datepicker #pago />
              <mat-error>{{ error(form.controls.fechaPago) }}</mat-error>
            </mat-form-field>
            <mat-form-field>
              <mat-label>Medio</mat-label>
              <mat-select formControlName="medio" data-testid="prorroga-medio">
                @for (m of medios; track m) { <mat-option [value]="m">{{ m }}</mat-option> }
              </mat-select>
            </mat-form-field>
            <mat-form-field class="completo">
              <mat-label>Nota (opcional)</mat-label>
              <input matInput formControlName="nota" maxlength="500" data-testid="prorroga-nota" />
              <mat-error>{{ error(form.controls.nota) }}</mat-error>
            </mat-form-field>
            <div class="acciones completo">
              <button mat-flat-button type="submit" data-testid="prorroga-confirmar" [disabled]="op.ocupado() || calculando()">
                Confirmar prórroga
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
export class Prorroga implements OnInit {
  private readonly api = inject(ApiService);
  private readonly config = inject(ConfigService);
  readonly id = input.required<string>();
  protected readonly op = operacion(() => this.id());
  protected readonly error = mensajeError;
  protected readonly medios: MedioPago[] = ['Efectivo', 'Yape', 'Plin', 'Transferencia', 'Otro'];
  protected readonly previa = signal<ProrrogaVistaPrevia | null>(null);
  protected readonly calculando = signal(false);
  protected readonly hoy = signal<Date | null>(null);
  protected readonly minima = signal<Date | null>(null);
  protected readonly form = new FormGroup({
    nuevaFechaVencimiento: new FormControl<Date | null>(null),
    fechaPago: new FormControl<Date | null>(null, Validators.required),
    medio: new FormControl<MedioPago>('Efectivo', { nonNullable: true }),
    nota: new FormControl('', { nonNullable: true, validators: [Validators.maxLength(500)] }),
  });

  constructor() {
    this.form.controls.nuevaFechaVencimiento.valueChanges
      .pipe(takeUntilDestroyed())
      .subscribe((f) => {
        if (f && !Number.isNaN(f.getTime())) this.previsualizar(aIso(f));
      });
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
        this.previsualizar();
      };
      this.config.obtener().subscribe({ next: preparar, error: preparar });
    });
  }

  private previsualizar(nuevaFecha?: string) {
    this.calculando.set(true);
    this.op.mensajes.set([]);
    this.api.vistaPreviaProrroga(this.id(), nuevaFecha).subscribe({
      next: (v) => {
        this.calculando.set(false);
        this.previa.set(v);
        if (v.fechaEditable && !nuevaFecha) {
          this.form.controls.nuevaFechaVencimiento.setValue(aFecha(v.nuevaCuota.fechaVencimiento), {
            emitEvent: false,
          });
        }
      },
      error: (e) => {
        this.calculando.set(false);
        this.op.fallar(e, (error) => aplicarErrores(this.form, error));
      },
    });
  }

  protected confirmar() {
    const p = this.op.prestamo();
    const vista = this.previa();
    this.form.markAllAsTouched();
    if (!p || !vista || this.form.invalid || this.op.ocupado()) return;
    const v = this.form.getRawValue();
    this.op.ocupado.set(true);
    this.op.mensajes.set([]);
    this.api
      .prorrogar(p.id, {
        idempotencyKey: this.op.clave,
        version: p.version,
        fechaPago: aIso(v.fechaPago!),
        medio: v.medio,
        nota: v.nota.trim() || null,
        ...(vista.fechaEditable && v.nuevaFechaVencimiento
          ? { nuevaFechaVencimiento: aIso(v.nuevaFechaVencimiento) }
          : {}),
      })
      .subscribe({
        next: () => this.op.terminar('Prórroga registrada.', ['/prestamos', p.id]),
        error: (e) => this.op.fallar(e, (error) => aplicarErrores(this.form, error)),
      });
  }
}
