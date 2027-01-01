import { Component, inject, input, output, signal } from '@angular/core';
import { FormControl, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatCheckboxModule } from '@angular/material/checkbox';
import { MatInputModule } from '@angular/material/input';
import { Router, RouterLink } from '@angular/router';

import { leerError } from '../../core/api/errores';
import { destinoSeguro } from '../../core/auth/auth.guard';
import { AuthService } from '../../core/auth/auth.service';
import { aplicarErrores, mensajeError } from '../../shared/formularios';
import { Aviso } from '../../shared/ui';
import { BotonGoogle } from './boton-google';

/** Entrada con Google, incluido el paso del primer ingreso: pedir el nombre del negocio. */
@Component({
  selector: 'app-acceso-google',
  imports: [ReactiveFormsModule, RouterLink, MatCheckboxModule, MatButtonModule, MatInputModule, Aviso, BotonGoogle],
  styleUrl: './auth.scss',
  template: `
    <app-aviso [mensajes]="mensajes()" />
    @if (credencialNueva()) {
      <p class="centrado">Es su primer ingreso con Google. ¿Cómo se llama su negocio?</p>
      <form [formGroup]="negocio" (ngSubmit)="crearNegocio()" novalidate>
        <mat-form-field class="ancho" appearance="outline">
          <mat-label>Nombre del negocio</mat-label>
          <input matInput formControlName="nombreNegocio" autocomplete="organization" data-testid="google-negocio" />
          <mat-error>{{ error(negocio.controls.nombreNegocio) }}</mat-error>
        </mat-form-field>
        <mat-checkbox formControlName="aceptaTerminos" data-testid="google-terminos">
          Acepto los <a class="enlace" routerLink="/terminos" target="_blank">términos</a> y la
          <a class="enlace" routerLink="/privacidad" target="_blank">política de privacidad</a>
        </mat-checkbox>
        <button mat-flat-button type="submit" class="ancho principal" data-testid="google-crear" [disabled]="enviando()">
          {{ enviando() ? 'Creando…' : 'Crear y entrar' }}
        </button>
        <button mat-button type="button" class="ancho" (click)="cancelar()">Usar otra cuenta</button>
      </form>
    } @else {
      <app-boton-google [clientId]="clientId()" (credencial)="entrar($event)" />
    }
  `,
})
export class AccesoGoogle {
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  readonly clientId = input.required<string>();
  readonly returnUrl = input<string>();
  /** true mientras se pide el nombre del negocio: la pantalla oculta el resto. */
  readonly pidiendoNegocio = output<boolean>();
  protected readonly error = mensajeError;
  protected readonly enviando = signal(false);
  protected readonly mensajes = signal<string[]>([]);
  protected readonly credencialNueva = signal<string | null>(null);
  protected readonly negocio = new FormGroup({
    nombreNegocio: new FormControl('', {
      nonNullable: true,
      validators: [Validators.required, Validators.minLength(2), Validators.maxLength(150)],
    }),
    aceptaTerminos: new FormControl(false, { nonNullable: true, validators: [Validators.requiredTrue] }),
  });

  entrar(credencial: string) {
    this.mensajes.set([]);
    this.auth.google(credencial).subscribe({
      next: () => this.alTablero(),
      error: (e) => {
        const fallo = leerError(e);
        if (fallo.code === 'registro_requerido') this.pedir(credencial);
        else this.mensajes.set([fallo.mensaje]);
      },
    });
  }

  crearNegocio() {
    this.negocio.markAllAsTouched();
    const credencial = this.credencialNueva();
    if (this.negocio.invalid || this.enviando() || !credencial) return;
    this.enviando.set(true);
    this.mensajes.set([]);
    this.auth.google(credencial, this.negocio.getRawValue().nombreNegocio.trim(), true).subscribe({
      next: () => this.alTablero(),
      error: (e) => {
        this.enviando.set(false);
        const fallo = leerError(e);
        // El token de Google vence: se vuelve a pedir.
        if (fallo.code === 'google_invalido') this.cancelar();
        this.mensajes.set(aplicarErrores(this.negocio, fallo));
      },
    });
  }

  protected cancelar() {
    this.pedir(null);
    this.mensajes.set([]);
  }

  private pedir(credencial: string | null) {
    this.credencialNueva.set(credencial);
    this.pidiendoNegocio.emit(credencial !== null);
  }

  private alTablero() {
    void this.router.navigateByUrl(destinoSeguro(this.returnUrl()));
  }
}
