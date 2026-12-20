import { Component, inject, signal } from '@angular/core';
import {
  FormControl,
  FormGroup,
  ReactiveFormsModule,
  ValidatorFn,
  Validators,
} from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatInputModule } from '@angular/material/input';
import { Router, RouterLink } from '@angular/router';

import { leerError } from '../../core/api/errores';
import { AuthService } from '../../core/auth/auth.service';
import { aplicarErrores, mensajeError } from '../../shared/formularios';
import { Aviso } from '../../shared/ui';

const texto = (...validadores: ValidatorFn[]) =>
  new FormControl('', { nonNullable: true, validators: [Validators.required, ...validadores] });

@Component({
  selector: 'app-registro',
  imports: [ReactiveFormsModule, RouterLink, MatButtonModule, MatInputModule, Aviso],
  styleUrl: './auth.scss',
  template: `
    <main class="pagina estrecha">
      <h1>Crear cuenta</h1>
      <app-aviso [mensajes]="mensajes()" />
      <form [formGroup]="form" (ngSubmit)="enviar()" novalidate>
        <mat-form-field class="ancho">
          <mat-label>Nombre del negocio</mat-label>
          <input matInput formControlName="nombreNegocio" autocomplete="organization" data-testid="registro-negocio" />
          <mat-error>{{ error(form.controls.nombreNegocio) }}</mat-error>
        </mat-form-field>
        <mat-form-field class="ancho">
          <mat-label>Su nombre</mat-label>
          <input matInput formControlName="nombre" autocomplete="name" data-testid="registro-nombre" />
          <mat-error>{{ error(form.controls.nombre) }}</mat-error>
        </mat-form-field>
        <mat-form-field class="ancho">
          <mat-label>Correo</mat-label>
          <input matInput type="email" formControlName="email" autocomplete="username" data-testid="registro-email" />
          <mat-error>{{ error(form.controls.email) }}</mat-error>
        </mat-form-field>
        <mat-form-field class="ancho">
          <mat-label>Contraseña</mat-label>
          <input matInput type="password" formControlName="password" autocomplete="new-password" data-testid="registro-password" />
          <mat-hint>Mínimo 10 caracteres, con mayúscula, minúscula y número.</mat-hint>
          <mat-error>{{ error(form.controls.password) }}</mat-error>
        </mat-form-field>
        <button mat-flat-button type="submit" class="ancho" data-testid="registro-enviar" [disabled]="enviando()">
          {{ enviando() ? 'Creando…' : 'Crear cuenta' }}
        </button>
      </form>
      <a class="enlace" routerLink="/login">Ya tengo una cuenta</a>
    </main>
  `,
})
export class Registro {
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  protected readonly error = mensajeError;
  protected readonly enviando = signal(false);
  protected readonly mensajes = signal<string[]>([]);
  protected readonly form = new FormGroup({
    nombreNegocio: texto(Validators.minLength(2), Validators.maxLength(150)),
    nombre: texto(Validators.minLength(2), Validators.maxLength(100)),
    email: texto(Validators.email),
    password: texto((c) =>
      /^(?=.*[a-z])(?=.*[A-Z])(?=.*\d).{10,}$/.test(c.value) ? null : { password: true },
    ),
  });

  protected enviar() {
    this.form.markAllAsTouched();
    if (this.form.invalid || this.enviando()) return;
    this.enviando.set(true);
    this.mensajes.set([]);
    this.auth.registrar(this.form.getRawValue()).subscribe({
      next: () => void this.router.navigateByUrl('/'),
      error: (e) => {
        this.enviando.set(false);
        this.mensajes.set(aplicarErrores(this.form, leerError(e)));
      },
    });
  }
}
