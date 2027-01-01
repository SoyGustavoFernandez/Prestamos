import { Component, inject, input, OnInit, signal } from '@angular/core';
import {
  AbstractControl,
  FormControl,
  FormGroup,
  ReactiveFormsModule,
  ValidatorFn,
  Validators,
} from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatInputModule } from '@angular/material/input';
import { Router, RouterLink } from '@angular/router';

import { ApiService } from '../../core/api/api.service';
import { leerError } from '../../core/api/errores';
import { Cliente, ClienteInput } from '../../core/api/models';
import { aplicarErrores, mensajeError } from '../../shared/formularios';
import { Notificar } from '../../shared/notificar';
import { recurso } from '../../shared/recurso';
import { Aviso, EstadoCarga } from '../../shared/ui';
import { tap } from 'rxjs';

export function dniValido(c: AbstractControl) {
  return !c.value || /^\d{8}$/.test(c.value.trim()) ? null : { dni: true };
}

export function telefonoValido(c: AbstractControl) {
  const limpio = String(c.value ?? '').replace(/[\s\-+]/g, '');
  return !limpio || /^(51)?9\d{8}$/.test(limpio) ? null : { telefono: true };
}

const campo = (max: number, ...extra: ValidatorFn[]) =>
  new FormControl('', { nonNullable: true, validators: [Validators.maxLength(max), ...extra] });

import { AvisoLimite } from '../../shared/aviso-limite';

@Component({
  selector: 'app-cliente-form',
  imports: [AvisoLimite, ReactiveFormsModule, RouterLink, MatButtonModule, MatInputModule, Aviso, EstadoCarga],
  template: `
    <div class="pagina estrecha">
      <h1>{{ id() ? 'Editar cliente' : 'Nuevo cliente' }}</h1>
      <app-estado-carga [cargando]="cliente.cargando()" [error]="cliente.error()" (reintentar)="cliente.recargar()" />
      @if (!id()) {
        <app-aviso-limite recurso="clientes" (agotado)="sinCupo.set($event)" />
      }
      @if ((!id() && !sinCupo()) || cliente.datos()) {
        <app-aviso [mensajes]="mensajes()" />
        <form class="formulario" [formGroup]="form" (ngSubmit)="guardar()" novalidate>
          <mat-form-field>
            <mat-label>Nombres</mat-label>
            <input matInput formControlName="nombres" data-testid="cliente-nombres" required />
            <mat-error>{{ error(form.controls.nombres) }}</mat-error>
          </mat-form-field>
          <mat-form-field>
            <mat-label>Apellidos</mat-label>
            <input matInput formControlName="apellidos" data-testid="cliente-apellidos" required />
            <mat-error>{{ error(form.controls.apellidos) }}</mat-error>
          </mat-form-field>
          <mat-form-field>
            <mat-label>DNI</mat-label>
            <input matInput inputmode="numeric" maxlength="8" formControlName="dni" data-testid="cliente-dni" />
            <mat-error>{{ error(form.controls.dni) }}</mat-error>
          </mat-form-field>
          <mat-form-field>
            <mat-label>Celular / WhatsApp</mat-label>
            <input matInput type="tel" inputmode="tel" formControlName="telefono" data-testid="cliente-telefono" required />
            <mat-error>{{ error(form.controls.telefono) }}</mat-error>
          </mat-form-field>
          <mat-form-field class="completo">
            <mat-label>Dirección</mat-label>
            <input matInput formControlName="direccion" data-testid="cliente-direccion" />
            <mat-error>{{ error(form.controls.direccion) }}</mat-error>
          </mat-form-field>
          <mat-form-field class="completo">
            <mat-label>Referencia</mat-label>
            <input matInput formControlName="referencia" data-testid="cliente-referencia" />
            <mat-error>{{ error(form.controls.referencia) }}</mat-error>
          </mat-form-field>
          <mat-form-field class="completo">
            <mat-label>Notas</mat-label>
            <textarea matInput rows="3" formControlName="notas" data-testid="cliente-notas"></textarea>
            <mat-error>{{ error(form.controls.notas) }}</mat-error>
          </mat-form-field>
          <div class="acciones completo">
            <button mat-flat-button type="submit" data-testid="cliente-guardar" [disabled]="guardando()">Guardar</button>
            <a mat-button [routerLink]="id() ? ['/clientes', id()] : ['/clientes']">Cancelar</a>
          </div>
        </form>
      }
    </div>
  `,
})
export class ClienteForm implements OnInit {
  private readonly api = inject(ApiService);
  private readonly router = inject(Router);
  private readonly notificar = inject(Notificar);
  readonly id = input<string>();
  /** `prestamo`: al guardar se continúa creando un préstamo. */
  readonly volver = input<string>();
  protected readonly sinCupo = signal(false);
  protected readonly error = mensajeError;
  protected readonly guardando = signal(false);
  protected readonly mensajes = signal<string[]>([]);
  protected readonly form = new FormGroup({
    nombres: campo(100, Validators.required),
    apellidos: campo(100, Validators.required),
    dni: campo(8, dniValido),
    telefono: campo(20, Validators.required, telefonoValido),
    direccion: campo(250),
    referencia: campo(250),
    notas: campo(1000),
  });
  protected readonly cliente = recurso(() =>
    this.api.cliente(this.id()!).pipe(
      tap((c) =>
        this.form.patchValue({
          ...c,
          dni: c.dni ?? '',
          direccion: c.direccion ?? '',
          referencia: c.referencia ?? '',
          notas: c.notas ?? '',
        }),
      ),
    ),
  );

  ngOnInit() {
    if (this.id()) this.cliente.recargar();
  }

  protected guardar() {
    this.form.markAllAsTouched();
    if (this.form.invalid || this.guardando()) return;
    this.guardando.set(true);
    this.mensajes.set([]);
    const v = this.form.getRawValue();
    const opcional = (t: string) => t.trim() || null;
    const datos: ClienteInput = {
      nombres: v.nombres.trim(),
      apellidos: v.apellidos.trim(),
      dni: opcional(v.dni),
      telefono: v.telefono.trim(),
      direccion: opcional(v.direccion),
      referencia: opcional(v.referencia),
      notas: opcional(v.notas),
    };
    const id = this.id();
    (id ? this.api.editarCliente(id, datos) : this.api.crearCliente(datos)).subscribe({
      next: (c: Cliente) => {
        this.notificar.mostrar('Cliente guardado.');
        if (this.volver() === 'prestamo') {
          void this.router.navigate(['/prestamos/nuevo'], { queryParams: { clienteId: c.id } });
        } else {
          void this.router.navigate(['/clientes', c.id]);
        }
      },
      error: (e) => {
        this.guardando.set(false);
        const error = leerError(e);
        this.mensajes.set(aplicarErrores(this.form, error));
        if (error.code === 'dni_duplicado') {
          this.form.controls.dni.setErrors({ servidor: error.mensaje });
          this.form.controls.dni.markAsTouched();
        }
      },
    });
  }
}
