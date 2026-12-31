import { Component, inject, signal } from '@angular/core';
import { FormControl, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatInputModule } from '@angular/material/input';
import { RouterLink } from '@angular/router';

import { leerError } from '../../core/api/errores';
import { AuthService } from '../../core/auth/auth.service';
import { mensajeError } from '../../shared/formularios';
import { Aviso } from '../../shared/ui';
import { AccesoMarco } from './acceso-marco';

@Component({
  selector: 'app-recuperar',
  imports: [ReactiveFormsModule, RouterLink, MatButtonModule, MatInputModule, Aviso, AccesoMarco],
  styleUrl: './auth.scss',
  template: `
    <app-acceso-marco>
      <h1>Recuperar contraseña</h1>
      @if (enviado()) {
        <p class="sub" role="status" data-testid="recuperar-enviado">
          Si hay una cuenta con ese correo, en unos minutos llegará un enlace para poner una contraseña nueva. Vence en 30
          minutos. Si no lo ve, revise la carpeta de spam.
        </p>
      } @else {
        <p class="sub">Escriba su correo y le enviaremos un enlace.</p>
        <app-aviso [mensajes]="mensajes()" />
        <form [formGroup]="form" (ngSubmit)="enviar()" novalidate>
          <mat-form-field class="ancho">
            <mat-label>Correo</mat-label>
            <input matInput type="email" formControlName="email" autocomplete="username" data-testid="recuperar-email" />
            <mat-error>{{ error(form.controls.email) }}</mat-error>
          </mat-form-field>
          <button mat-flat-button type="submit" class="ancho principal" data-testid="recuperar-enviar" [disabled]="enviando()">
            {{ enviando() ? 'Enviando…' : 'Enviar enlace' }}
          </button>
        </form>
      }
      <p class="pie"><a class="enlace" routerLink="/login">Volver al inicio de sesión</a></p>
    </app-acceso-marco>
  `,
})
export class Recuperar {
  private readonly auth = inject(AuthService);
  protected readonly error = mensajeError;
  protected readonly enviando = signal(false);
  protected readonly enviado = signal(false);
  protected readonly mensajes = signal<string[]>([]);
  protected readonly form = new FormGroup({
    email: new FormControl('', { nonNullable: true, validators: [Validators.required, Validators.email] }),
  });

  protected enviar() {
    this.form.markAllAsTouched();
    if (this.form.invalid || this.enviando()) return;
    this.enviando.set(true);
    this.mensajes.set([]);
    this.auth.recuperar(this.form.getRawValue().email.trim()).subscribe({
      next: () => this.enviado.set(true),
      error: (e) => {
        this.enviando.set(false);
        this.mensajes.set([leerError(e).mensaje]);
      },
    });
  }
}
