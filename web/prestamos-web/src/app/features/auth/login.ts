import { Component, inject, input, signal } from '@angular/core';
import { FormControl, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatInputModule } from '@angular/material/input';
import { Router, RouterLink } from '@angular/router';

import { leerError } from '../../core/api/errores';
import { destinoSeguro } from '../../core/auth/auth.guard';
import { AuthService } from '../../core/auth/auth.service';
import { mensajeError } from '../../shared/formularios';
import { Aviso } from '../../shared/ui';

@Component({
  selector: 'app-login',
  imports: [ReactiveFormsModule, RouterLink, MatButtonModule, MatInputModule, Aviso],
  styleUrl: './auth.scss',
  template: `
    <main class="pagina estrecha">
      <h1>Iniciar sesión</h1>
      <app-aviso [mensajes]="mensajes()" />
      <form [formGroup]="form" (ngSubmit)="enviar()" novalidate>
        <mat-form-field class="ancho">
          <mat-label>Correo</mat-label>
          <input matInput type="email" formControlName="email" autocomplete="username" data-testid="login-email" />
          <mat-error>{{ error(form.controls.email) }}</mat-error>
        </mat-form-field>
        <mat-form-field class="ancho">
          <mat-label>Contraseña</mat-label>
          <input matInput type="password" formControlName="password" autocomplete="current-password" data-testid="login-password" />
          <mat-error>{{ error(form.controls.password) }}</mat-error>
        </mat-form-field>
        <button mat-flat-button type="submit" class="ancho" data-testid="login-enviar" [disabled]="enviando()">
          {{ enviando() ? 'Ingresando…' : 'Ingresar' }}
        </button>
      </form>
      <a class="enlace" routerLink="/registro" data-testid="ir-registro">Crear una cuenta</a>
    </main>
  `,
})
export class Login {
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  readonly returnUrl = input<string>();
  protected readonly error = mensajeError;
  protected readonly enviando = signal(false);
  protected readonly mensajes = signal<string[]>([]);
  protected readonly form = new FormGroup({
    email: new FormControl('', {
      nonNullable: true,
      validators: [Validators.required, Validators.email],
    }),
    password: new FormControl('', { nonNullable: true, validators: [Validators.required] }),
  });

  protected enviar() {
    this.form.markAllAsTouched();
    if (this.form.invalid || this.enviando()) return;
    this.enviando.set(true);
    this.mensajes.set([]);
    const { email, password } = this.form.getRawValue();
    this.auth.login(email.trim(), password).subscribe({
      next: () => void this.router.navigateByUrl(destinoSeguro(this.returnUrl())),
      error: (e) => {
        this.enviando.set(false);
        this.mensajes.set([leerError(e).mensaje]);
      },
    });
  }
}
