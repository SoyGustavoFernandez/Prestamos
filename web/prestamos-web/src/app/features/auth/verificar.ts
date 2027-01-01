import { Component, inject, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { ActivatedRoute, RouterLink } from '@angular/router';

import { leerError } from '../../core/api/errores';
import { AuthService } from '../../core/auth/auth.service';
import { AccesoMarco } from './acceso-marco';

/** Llega desde el enlace del correo de registro (`/verificar#…`). */
@Component({
  selector: 'app-verificar',
  imports: [RouterLink, MatButtonModule, AccesoMarco],
  styleUrl: './auth.scss',
  template: `
    <app-acceso-marco>
      <h1>Confirmar correo</h1>
      <p class="sub" role="status" data-testid="verificar-estado">{{ estado() }}</p>
      <a mat-flat-button class="ancho principal" routerLink="/login">Ir al inicio de sesión</a>
    </app-acceso-marco>
  `,
})
export class Verificar {
  protected readonly estado = signal('Confirmando…');

  constructor() {
    const token = inject(ActivatedRoute).snapshot.fragment;
    if (!token) {
      this.estado.set('Este enlace está incompleto.');
      return;
    }
    inject(AuthService)
      .verificar(token)
      .subscribe({
        next: () => this.estado.set('Su correo quedó confirmado. Ya puede ingresar.'),
        error: (e) => this.estado.set(leerError(e).mensaje),
      });
  }
}
