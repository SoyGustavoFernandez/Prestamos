import { HttpClient } from '@angular/common/http';
import { Component, inject, signal } from '@angular/core';
import { MatCheckboxModule } from '@angular/material/checkbox';

import { leerError } from '../../core/api/errores';
import { Notificar } from '../../shared/notificar';

interface Estado {
  activo: boolean;
  disponible: boolean;
  diasRestantes: number | null;
}

@Component({
  selector: 'app-resumen-correo',
  imports: [MatCheckboxModule],
  template: `
    @if (estado(); as e) {
      @if (e.disponible) {
        <section class="tarjeta">
          <h2>Resumen diario por correo</h2>
          <mat-checkbox data-testid="resumen-correo" [checked]="e.activo" (change)="cambiar($event.checked)">
            Enviarme cada mañana a quién cobrar
          </mat-checkbox>
          @if (e.diasRestantes !== null) {
            <p>Prueba gratuita: quedan {{ e.diasRestantes }} días.</p>
          }
        </section>
      }
    }
  `,
})
export class ResumenCorreo {
  private readonly http = inject(HttpClient);
  private readonly notificar = inject(Notificar);
  protected readonly estado = signal<Estado | null>(null);

  constructor() {
    this.cargar();
  }

  protected cambiar(activo: boolean) {
    this.http.put<void>('/api/v1/resumen-correo', { activo }).subscribe({
      next: () => this.cargar(),
      error: (e) => {
        this.notificar.mostrar(leerError(e).mensaje);
        this.cargar();
      },
    });
  }

  private cargar() {
    this.estado.set(null);
    this.http.get<Estado>('/api/v1/resumen-correo').subscribe({ next: (e) => this.estado.set(e), error: () => undefined });
  }
}
