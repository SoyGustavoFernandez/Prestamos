import { Component, inject, signal } from '@angular/core';
import {
  FormControl,
  FormGroup,
  ReactiveFormsModule,
  ValidatorFn,
  Validators,
} from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatCheckboxModule } from '@angular/material/checkbox';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { Router, RouterLink } from '@angular/router';

import { leerError } from '../../core/api/errores';
import { Acceso } from '../../core/api/models';
import { AuthService } from '../../core/auth/auth.service';
import { aplicarErrores, mensajeError } from '../../shared/formularios';
import { Aviso } from '../../shared/ui';
import { AccesoGoogle } from './acceso-google';
import { AccesoMarco } from './acceso-marco';

const texto = (...validadores: ValidatorFn[]) =>
  new FormControl('', { nonNullable: true, validators: [Validators.required, ...validadores] });

@Component({
  selector: 'app-registro',
  imports: [
    ReactiveFormsModule,
    RouterLink,
    MatButtonModule,
    MatCheckboxModule,
    MatIconModule,
    MatInputModule,
    Aviso,
    AccesoGoogle,
    AccesoMarco,
  ],
  styleUrl: './auth.scss',
  template: `
    <app-acceso-marco>
      @if (pendiente()) {
        <h1>Revise su correo</h1>
        <p class="sub" role="status" data-testid="registro-pendiente">
          Le enviamos un enlace para activar su cuenta. Vence en 24 horas. Si no lo ve, revise la carpeta de spam.
        </p>
        <p class="pie"><a class="enlace" routerLink="/login">Ir al inicio de sesión</a></p>
      } @else {
      <h1>Crear cuenta</h1>
      <p class="sub">Empiece a llevar sus préstamos en orden.</p>
      @if (acceso()?.googleClientId; as clientId) {
        <app-acceso-google [clientId]="clientId" (pidiendoNegocio)="soloGoogle.set($event)" />
        @if (!soloGoogle()) {
          <div class="separador">o con su correo</div>
        }
      }
      <app-aviso [mensajes]="mensajes()" />
      <form [hidden]="soloGoogle()" [formGroup]="form" (ngSubmit)="enviar()" novalidate>
        <mat-form-field class="ancho" appearance="outline">
          <mat-label>Nombre del negocio</mat-label>
          <input matInput formControlName="nombreNegocio" autocomplete="organization" data-testid="registro-negocio" />
          <mat-error>{{ error(form.controls.nombreNegocio) }}</mat-error>
        </mat-form-field>
        <mat-form-field class="ancho" appearance="outline">
          <mat-label>Su nombre</mat-label>
          <input matInput formControlName="nombre" autocomplete="name" data-testid="registro-nombre" />
          <mat-error>{{ error(form.controls.nombre) }}</mat-error>
        </mat-form-field>
        <mat-form-field class="ancho" appearance="outline">
          <mat-label>Correo</mat-label>
          <input matInput type="email" formControlName="email" autocomplete="username" data-testid="registro-email" />
          <mat-error>{{ error(form.controls.email) }}</mat-error>
        </mat-form-field>
        <mat-form-field class="ancho clave" appearance="outline" subscriptSizing="dynamic">
          <mat-label>Contraseña</mat-label>
          <input matInput [type]="visible() ? 'text' : 'password'" formControlName="password" autocomplete="new-password" data-testid="registro-password" />
          <button mat-icon-button matSuffix type="button" (click)="visible.set(!visible())" [attr.aria-label]="visible() ? 'Ocultar contraseña' : 'Mostrar contraseña'" [attr.aria-pressed]="visible()">
            <mat-icon aria-hidden="true">{{ visible() ? 'visibility_off' : 'visibility' }}</mat-icon>
          </button>
          <mat-hint>Mínimo 10 caracteres, con mayúscula, minúscula y número.</mat-hint>
          <mat-error>{{ error(form.controls.password) }}</mat-error>
        </mat-form-field>
        <mat-checkbox formControlName="aceptaTerminos" data-testid="registro-terminos">
          Acepto los <a class="enlace" routerLink="/terminos" target="_blank">términos</a> y la
          <a class="enlace" routerLink="/privacidad" target="_blank">política de privacidad</a>
        </mat-checkbox>
        @if (form.controls.aceptaTerminos.touched && form.controls.aceptaTerminos.invalid) {
          <p class="error" role="alert">Debe aceptarlos para crear la cuenta.</p>
        }
        <button mat-flat-button type="submit" class="ancho principal" data-testid="registro-enviar" [disabled]="enviando()">
          {{ enviando() ? 'Creando…' : 'Crear cuenta' }}
        </button>
      </form>
      <p class="pie">¿Ya tiene cuenta? <a class="enlace" routerLink="/login">Inicie sesión</a></p>
      }
    </app-acceso-marco>
  `,
})
export class Registro {
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  protected readonly error = mensajeError;
  protected readonly enviando = signal(false);
  protected readonly visible = signal(false);
  protected readonly soloGoogle = signal(false);
  protected readonly pendiente = signal(false);
  protected readonly acceso = signal<Acceso | null>(null);
  protected readonly mensajes = signal<string[]>([]);
  protected readonly form = new FormGroup({
    nombreNegocio: texto(Validators.minLength(2), Validators.maxLength(150)),
    nombre: texto(Validators.minLength(2), Validators.maxLength(100)),
    email: texto(Validators.email),
    password: texto((c) =>
      /^(?=.*[a-z])(?=.*[A-Z])(?=.*\d).{10,}$/.test(c.value) ? null : { password: true },
    ),
    aceptaTerminos: new FormControl(false, { nonNullable: true, validators: [Validators.requiredTrue] }),
  });

  constructor() {
    this.auth.acceso().subscribe((a) => {
      this.acceso.set(a);
      if (!a.conContrasena) void this.router.navigateByUrl('/login');
    });
  }

  protected enviar() {
    this.form.markAllAsTouched();
    if (this.form.invalid || this.enviando()) return;
    this.enviando.set(true);
    this.mensajes.set([]);
    this.auth.registrar(this.form.getRawValue()).subscribe({
      next: (entro) => {
        if (entro) void this.router.navigateByUrl('/');
        else this.pendiente.set(true);
      },
      error: (e) => {
        this.enviando.set(false);
        this.mensajes.set(aplicarErrores(this.form, leerError(e)));
      },
    });
  }
}
