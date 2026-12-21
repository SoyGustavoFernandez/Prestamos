import { Component, inject, input, OnInit, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormControl, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatDatepicker, MatDatepickerInput, MatDatepickerToggle } from '@angular/material/datepicker';
import { MatInputModule } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';
import { RouterLink } from '@angular/router';
import { catchError, debounceTime, distinctUntilChanged, map, of, Subject, switchMap, tap } from 'rxjs';

import { ApiService } from '../../core/api/api.service';
import { leerError } from '../../core/api/errores';
import { MedioPago, PagoVistaPrevia } from '../../core/api/models';
import { ConfigService } from '../../core/config.service';
import { aFecha, aIso } from '../../shared/fechas';
import { aplicarErrores, mensajeError, montoValido } from '../../shared/formularios';
import { leerMonto } from '../../shared/numeros';
import { FechaPipe } from '../../shared/pipes/fecha.pipe';
import { MonedaPipe } from '../../shared/pipes/moneda.pipe';
import { Aviso, Estado, EstadoCarga } from '../../shared/ui';
import { operacion } from './operacion';

@Component({
  selector: 'app-pagar',
  imports: [ReactiveFormsModule, RouterLink, MatButtonModule, MatDatepicker, MatDatepickerInput, MatDatepickerToggle, MatInputModule, MatSelectModule, FechaPipe, MonedaPipe, Aviso, Estado, EstadoCarga],
  template: `
    <div class="pagina estrecha">
      <h1>Registrar pago</h1>
      <app-estado-carga [cargando]="op.cargando()" [error]="op.errorCarga()" (reintentar)="cargar()" />
      @if (op.prestamo(); as p) {
        <p>
          <strong>{{ p.cliente.nombreCompleto }}</strong> · {{ p.codigo }}<br />
          Saldo pendiente: <span data-testid="pago-saldo">{{ p.saldoPendiente | moneda }}</span>
        </p>
        @if (p.acciones.puedeRegistrarPago) {
          <form class="formulario" [formGroup]="form" (ngSubmit)="registrar()" novalidate>
            <mat-form-field class="completo">
              <mat-label>Monto (S/)</mat-label>
              <input matInput inputmode="decimal" formControlName="monto" data-testid="pago-monto" />
              <mat-error>{{ error(form.controls.monto) }}</mat-error>
            </mat-form-field>
            <mat-form-field>
              <mat-label>Fecha de pago</mat-label>
              <input matInput formControlName="fechaPago" data-testid="pago-fecha" [matDatepicker]="selector" [min]="minima()" [max]="hoy()" />
              <mat-datepicker-toggle matIconSuffix [for]="selector" />
              <mat-datepicker #selector />
              <mat-error>{{ error(form.controls.fechaPago) }}</mat-error>
            </mat-form-field>
            <mat-form-field>
              <mat-label>Medio</mat-label>
              <mat-select formControlName="medio" data-testid="pago-medio">
                @for (m of medios; track m) { <mat-option [value]="m">{{ m }}</mat-option> }
              </mat-select>
            </mat-form-field>
            <mat-form-field class="completo">
              <mat-label>Nota (opcional)</mat-label>
              <input matInput formControlName="nota" maxlength="500" data-testid="pago-nota" />
              <mat-error>{{ error(form.controls.nota) }}</mat-error>
            </mat-form-field>

            <section class="completo tarjeta" aria-live="polite" data-testid="pago-vista-previa">
              <h2>Se aplicará así</h2>
              @if (previa(); as v) {
                @for (a of v.aplicaciones; track a.cuotaId) {
                  <p data-testid="pago-aplicacion">
                    Cuota {{ a.numero }} ({{ a.fechaVencimiento | fecha }}):
                    <strong>{{ a.montoInteres + a.montoCapital | moneda }}</strong>
                    (interés {{ a.montoInteres | moneda }}, capital {{ a.montoCapital | moneda }}).
                    Queda {{ a.saldoDespues | moneda }} <app-estado [valor]="a.estadoResultante" />
                  </p>
                }
                <p data-testid="pago-saldo-despues">Saldo después del pago: <strong>{{ v.saldoDespues | moneda }}</strong></p>
                @if (v.cancelaPrestamo) { <app-estado valor="Cancelado" texto="Con este pago se cancela el préstamo" /> }
              } @else {
                <p>{{ calculando() ? 'Calculando…' : 'Ingrese un monto válido para ver la aplicación.' }}</p>
              }
            </section>

            <app-aviso class="completo" [mensajes]="op.mensajes()" />
            <div class="acciones completo">
              <button mat-flat-button type="submit" data-testid="pago-confirmar" [disabled]="op.ocupado() || !previa()">
                {{ op.ocupado() ? 'Registrando…' : 'Confirmar pago' }}
              </button>
              <a mat-button [routerLink]="volver() === 'tablero' ? ['/'] : ['/prestamos', p.id]">Cancelar</a>
            </div>
          </form>
        } @else {
          <p class="vacio">Este préstamo no admite pagos.</p>
          <a mat-stroked-button [routerLink]="['/prestamos', p.id]">Ver préstamo</a>
        }
      }
    </div>
  `,
})
export class Pagar implements OnInit {
  private readonly api = inject(ApiService);
  private readonly config = inject(ConfigService);
  readonly id = input.required<string>();
  readonly volver = input<string>();
  protected readonly op = operacion(() => this.id());
  protected readonly error = mensajeError;
  protected readonly medios: MedioPago[] = ['Efectivo', 'Yape', 'Plin', 'Transferencia', 'Otro'];
  protected readonly previa = signal<PagoVistaPrevia | null>(null);
  protected readonly calculando = signal(false);
  protected readonly hoy = signal<Date | null>(null);
  protected readonly minima = signal<Date | null>(null);
  private readonly montos = new Subject<string>();
  protected readonly form = new FormGroup({
    monto: new FormControl('', { nonNullable: true, validators: [Validators.required, montoValido()] }),
    fechaPago: new FormControl<Date | null>(null, Validators.required),
    medio: new FormControl<MedioPago>('Efectivo', { nonNullable: true }),
    nota: new FormControl('', { nonNullable: true, validators: [Validators.maxLength(500)] }),
  });

  constructor() {
    this.montos
      .pipe(
        map((t) => leerMonto(t)),
        distinctUntilChanged(),
        tap(() => {
          this.previa.set(null);
          this.calculando.set(true);
        }),
        debounceTime(300),
        switchMap((monto) =>
          monto
            ? this.api.vistaPreviaPago(this.id(), monto).pipe(
                catchError((e) => {
                  const error = leerError(e);
                  this.op.mensajes.set([error.errores['monto']?.[0] ?? error.mensaje]);
                  return of(null);
                }),
              )
            : of(null),
        ),
        takeUntilDestroyed(),
      )
      .subscribe((v) => {
        this.calculando.set(false);
        this.previa.set(v);
      });
    this.form.controls.monto.valueChanges.pipe(takeUntilDestroyed()).subscribe((t) => {
      this.op.mensajes.set([]);
      this.montos.next(t);
    });
  }

  ngOnInit() {
    this.cargar();
  }

  protected cargar() {
    this.op.cargar((p) => {
      // La configuración (zona horaria) define "hoy"; si falla se usa America/Lima.
      const preparar = () => {
        const hoy = aFecha(this.config.hoy());
        this.hoy.set(hoy);
        this.minima.set(aFecha(p.fechaEntrega));
        this.form.controls.fechaPago.setValue(hoy);
        if (p.montoSugerido > 0) this.form.controls.monto.setValue(p.montoSugerido.toFixed(2));
      };
      this.config.obtener().subscribe({ next: preparar, error: preparar });
    });
  }

  protected registrar() {
    const p = this.op.prestamo();
    this.form.markAllAsTouched();
    if (!p || this.form.invalid || !this.previa() || this.op.ocupado()) return;
    const v = this.form.getRawValue();
    this.op.ocupado.set(true);
    this.op.mensajes.set([]);
    this.api
      .registrarPago(p.id, {
        idempotencyKey: this.op.clave,
        version: p.version,
        monto: leerMonto(v.monto)!,
        fechaPago: aIso(v.fechaPago!),
        medio: v.medio,
        nota: v.nota.trim() || null,
      })
      .subscribe({
        next: () =>
          this.op.terminar(
            'Pago registrado.',
            this.volver() === 'tablero' ? ['/'] : ['/prestamos', p.id],
          ),
        error: (e) => this.op.fallar(e, (error) => aplicarErrores(this.form, error)),
      });
  }
}
