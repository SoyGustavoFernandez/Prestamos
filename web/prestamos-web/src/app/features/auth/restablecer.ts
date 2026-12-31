import { Component, inject, signal } from '@angular/core';
import { FormControl, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { ActivatedRoute, RouterLink } from '@angular/router';

import { leerError } from '../../core/api/errores';
import { AuthService } from '../../core/auth/auth.service';
import { aplicarErrores, mensajeError } from '../../shared/formularios';
import { Aviso } from '../../shared/ui';
import { AccesoMarco } from './acceso-marco';

/** Llega desde el enlace del correo; el token viene en el fragmento (`/restablecer#…`). */
@Component({
  selector: 'app-restablecer',
  imports: [ReactiveFormsModule, RouterLink, MatButtonModule, MatIconModule, MatInputModule, Aviso, AccesoMarco],
  styleUrl: './auth.scss',
  template: `
    <app-acceso-marco>
      <h1>Contraseña nueva</h1>
      @if (listo()) {
        <p class="sub" role="status" data-testid="restablecer-listo">Su contraseña se cambió. Ya puede ingresar.</p>
      } @else if (!token) {
        <p class="sub">Este enlace está incompleto. Pida uno nuevo.</p>
        <a mat-flat-button class="ancho principal" routerLink="/recuperar">Pedir otro enlace</a>
      } @else {
        <p class="sub">Elija la contraseña que usará desde ahora.</p>
        <app-aviso [mensajes]="mensajes()" />
        <form [formGroup]="form" (ngSubmit)="guardar()" novalidate>
          <mat-form-field class="ancho clave" subscriptSizing="dynamic">
            <mat-label>Contraseña nueva</mat-label>
            <input matInput [type]="visible() ? 'text' : 'password'" formControlName="password" autocomplete="new-password" data-testid="restablecer-password" />
            <button mat-icon-button matSuffix type="button" (click)="visible.set(!visible())" [attr.aria-label]="visible() ? 'Ocultar contraseña' : 'Mostrar contraseña'" [attr.aria-pressed]="visible()">
              <mat-icon aria-hidden="true">{{ visible() ? 'visibility_off' : 'visibility' }}</mat-icon>
            </button>
            <mat-hint>Mínimo 10 caracteres, con mayúscula, minúscula y número.</mat-hint>
            <mat-error>{{ error(form.controls.password) }}</mat-error>
          </mat-form-field>
          <button mat-flat-button type="submit" class="ancho principal" data-testid="restablecer-guardar" [disabled]="enviando()">
            {{ enviando() ? 'Guardando…' : 'Guardar contraseña' }}
          </button>
        </form>
      }
      <p class="pie"><a class="enlace" routerLink="/login">Ir al inicio de sesión</a></p>
    </app-acceso-marco>
  `,
})
export class Restablecer {
  private readonly auth = inject(AuthService);
  protected readonly token = inject(ActivatedRoute).snapshot.fragment;
  protected readonly error = mensajeError;
  protected readonly enviando = signal(false);
  protected readonly listo = signal(false);
  protected readonly visible = signal(false);
  protected readonly mensajes = signal<string[]>([]);
  protected readonly form = new FormGroup({
    password: new FormControl('', {
      nonNullable: true,
      validators: [
        Validators.required,
        (c) => (/^(?=.*[a-z])(?=.*[A-Z])(?=.*\d).{10,}$/.test(c.value) ? null : { password: true }),
      ],
    }),
  });

  protected guardar() {
    this.form.markAllAsTouched();
    if (this.form.invalid || this.enviando() || !this.token) return;
    this.enviando.set(true);
    this.mensajes.set([]);
    this.auth.restablecer(this.token, this.form.getRawValue().password).subscribe({
      next: () => {
        this.listo.set(true);
        this.auth.olvidar();
      },
      error: (e) => {
        this.enviando.set(false);
        this.mensajes.set(aplicarErrores(this.form, leerError(e)));
      },
    });
  }
}
