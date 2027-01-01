import { Component, inject, input, signal } from '@angular/core';
import { FormControl, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { Router, RouterLink } from '@angular/router';

import { ErrorApi, leerError } from '../../core/api/errores';
import { Acceso } from '../../core/api/models';
import { destinoSeguro } from '../../core/auth/auth.guard';
import { AuthService } from '../../core/auth/auth.service';
import { mensajeError } from '../../shared/formularios';
import { Aviso, EstadoCarga } from '../../shared/ui';
import { AccesoGoogle } from './acceso-google';
import { AccesoMarco } from './acceso-marco';

@Component({
  selector: 'app-login',
  imports: [
    ReactiveFormsModule,
    RouterLink,
    MatButtonModule,
    MatIconModule,
    MatInputModule,
    Aviso,
    EstadoCarga,
    AccesoGoogle,
    AccesoMarco,
  ],
  styleUrl: './auth.scss',
  template: `
    <app-acceso-marco>
      <h1>Bienvenido</h1>
      <p class="sub">Ingrese para ver sus cobros de hoy.</p>

      @if (acceso(); as a) {
        @if (a.googleClientId) {
          <app-acceso-google
            [clientId]="a.googleClientId"
            [returnUrl]="returnUrl()"
            (pidiendoNegocio)="soloGoogle.set($event)"
          />
        }

        @if (a.conContrasena && !soloGoogle()) {
          @if (a.googleClientId) {
            <div class="separador">o con su correo</div>
          }
          <app-aviso [mensajes]="mensajes()" />
          <form [formGroup]="form" (ngSubmit)="enviar()" novalidate>
            <mat-form-field class="ancho" appearance="outline">
              <mat-label>Correo</mat-label>
              <input matInput type="email" formControlName="email" autocomplete="username" data-testid="login-email" />
              <mat-error>{{ error(form.controls.email) }}</mat-error>
            </mat-form-field>
            <mat-form-field class="ancho" appearance="outline">
              <mat-label>Contraseña</mat-label>
              <input matInput [type]="visible() ? 'text' : 'password'" formControlName="password" autocomplete="current-password" data-testid="login-password" />
              <button mat-icon-button matSuffix type="button" (click)="visible.set(!visible())" [attr.aria-label]="visible() ? 'Ocultar contraseña' : 'Mostrar contraseña'" [attr.aria-pressed]="visible()">
                <mat-icon aria-hidden="true">{{ visible() ? 'visibility_off' : 'visibility' }}</mat-icon>
              </button>
              <mat-error>{{ error(form.controls.password) }}</mat-error>
            </mat-form-field>
            @if (a.recuperacion) {
              <p class="olvido"><a class="enlace" routerLink="/recuperar" data-testid="login-olvido">¿Olvidó su contraseña?</a></p>
            }
            <button mat-flat-button type="submit" class="ancho principal" data-testid="login-enviar" [disabled]="enviando()">
              {{ enviando() ? 'Ingresando…' : 'Ingresar' }}
            </button>
          </form>
          <p class="pie">
            ¿No tiene cuenta?
            <a class="enlace" routerLink="/registro" data-testid="ir-registro">Regístrese</a>
          </p>
        }
      } @else {
        <app-estado-carga [cargando]="!fallo()" [error]="fallo()" (reintentar)="cargar()" />
        @if (!fallo()) {
          <p class="espera">Si nadie lo usó en la última hora, puede tardar hasta dos minutos en abrir.</p>
        }
      }
    </app-acceso-marco>
  `,
})
export class Login {
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  readonly returnUrl = input<string>();
  protected readonly error = mensajeError;
  protected readonly enviando = signal(false);
  protected readonly visible = signal(false);
  protected readonly soloGoogle = signal(false);
  protected readonly mensajes = signal<string[]>([]);
  protected readonly acceso = signal<Acceso | null>(null);
  protected readonly fallo = signal<ErrorApi | null>(null);
  protected readonly form = new FormGroup({
    email: new FormControl('', {
      nonNullable: true,
      validators: [Validators.required, Validators.email],
    }),
    password: new FormControl('', { nonNullable: true, validators: [Validators.required] }),
  });

  constructor() {
    this.cargar();
  }

  protected cargar() {
    this.fallo.set(null);
    this.auth.acceso().subscribe({
      next: (a) => this.acceso.set(a),
      error: (e) => this.fallo.set(leerError(e)),
    });
  }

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
