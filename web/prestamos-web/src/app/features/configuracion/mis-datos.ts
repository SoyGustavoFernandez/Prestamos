import { HttpClient } from '@angular/common/http';
import { Component, inject, input, signal } from '@angular/core';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatInputModule } from '@angular/material/input';
import { RouterLink } from '@angular/router';

import { leerError } from '../../core/api/errores';
import { AuthService } from '../../core/auth/auth.service';
import { Notificar } from '../../shared/notificar';

@Component({
  selector: 'app-mis-datos',
  imports: [ReactiveFormsModule, RouterLink, MatButtonModule, MatInputModule],
  template: `
    <section class="tarjeta">
      <h2>Mis datos</h2>
      <p><a class="enlace" routerLink="/terminos">Términos de uso</a> · <a class="enlace" routerLink="/privacidad">Privacidad</a></p>
      <button mat-stroked-button type="button" data-testid="exportar-datos" (click)="descargar()">Descargar mis datos</button>
      @if (eliminando()) {
        <p>Se borrarán para siempre sus clientes, préstamos, pagos y contratos. Para confirmar, escriba <strong>{{ negocio() }}</strong>.</p>
        <mat-form-field class="ancho">
          <mat-label>Nombre del negocio</mat-label>
          <input matInput [formControl]="confirmacion" data-testid="eliminar-confirmacion" autocomplete="off" />
        </mat-form-field>
        <div class="acciones">
          <button mat-flat-button type="button" data-testid="eliminar-cuenta-confirmar" [disabled]="confirmacion.value.trim() !== negocio()" (click)="eliminar()">Eliminar definitivamente</button>
          <button mat-button type="button" (click)="eliminando.set(false)">Cancelar</button>
        </div>
      } @else {
        <button mat-button type="button" data-testid="eliminar-cuenta" (click)="eliminando.set(true)">Eliminar mi cuenta</button>
      }
    </section>
  `,
})
export class MisDatos {
  private readonly http = inject(HttpClient);
  private readonly auth = inject(AuthService);
  private readonly notificar = inject(Notificar);
  readonly negocio = input.required<string>();
  protected readonly eliminando = signal(false);
  protected readonly confirmacion = new FormControl('', { nonNullable: true });

  protected descargar() {
    this.http.get('/api/v1/cuenta/exportar', { responseType: 'blob' }).subscribe({
      next: (archivo) => {
        const enlace = document.createElement('a');
        enlace.href = URL.createObjectURL(archivo);
        enlace.download = 'mis-datos.json';
        enlace.click();
        URL.revokeObjectURL(enlace.href);
      },
      error: () => this.notificar.mostrar('No se pudo descargar. Inténtelo de nuevo.'),
    });
  }

  protected eliminar() {
    this.http.post<void>('/api/v1/cuenta/eliminar', { confirmacion: this.confirmacion.value }).subscribe({
      next: () => this.auth.salir(),
      error: (e) => this.notificar.mostrar(leerError(e).mensaje),
    });
  }
}
