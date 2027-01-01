import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { Component, inject, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';

import { leerError } from '../../core/api/errores';
import { MonedaPipe } from '../../shared/pipes/moneda.pipe';
import { Notificar } from '../../shared/notificar';
import { recurso } from '../../shared/recurso';
import { EstadoCarga } from '../../shared/ui';

interface Mes {
  anio: number;
  mes: number;
  prestado: number;
  cobrado: number;
  interesCobrado: number;
}

@Component({
  selector: 'app-reportes',
  imports: [MatButtonModule, MatIconModule, MonedaPipe, EstadoCarga],
  template: `
    <div class="pagina">
      <div class="cabecera">
        <h1>Reportes</h1>
        <button mat-flat-button type="button" data-testid="exportar-excel" [disabled]="exportando()" (click)="exportar()">
          <mat-icon aria-hidden="true">download</mat-icon> Descargar Excel
        </button>
      </div>
      <app-estado-carga [cargando]="datos.cargando()" [error]="datos.error()" (reintentar)="datos.recargar()" />
      @if (datos.datos(); as meses) {
        <table class="tabla compacta">
          <thead><tr><th>Mes</th><th>Prestado</th><th>Cobrado</th><th>Interés cobrado</th></tr></thead>
          <tbody>
            @for (m of meses; track m.anio * 100 + m.mes) {
              <tr data-testid="reporte-mes">
                <td data-label="Mes">{{ nombres[m.mes - 1] }} {{ m.anio }}</td>
                <td data-label="Prestado" class="num">{{ m.prestado | moneda }}</td>
                <td data-label="Cobrado" class="num">{{ m.cobrado | moneda }}</td>
                <td data-label="Interés cobrado" class="num"><strong>{{ m.interesCobrado | moneda }}</strong></td>
              </tr>
            }
          </tbody>
        </table>
      }
    </div>
  `,
})
export class Reportes {
  private readonly http = inject(HttpClient);
  private readonly notificar = inject(Notificar);
  protected readonly nombres = ['Enero', 'Febrero', 'Marzo', 'Abril', 'Mayo', 'Junio', 'Julio', 'Agosto', 'Setiembre', 'Octubre', 'Noviembre', 'Diciembre'];
  protected readonly datos = recurso(() => this.http.get<Mes[]>('/api/v1/reportes/mensual'));
  protected readonly exportando = signal(false);

  constructor() {
    this.datos.recargar();
  }

  protected exportar() {
    this.exportando.set(true);
    this.http.post('/api/v1/reportes/excel', null, { responseType: 'blob' }).subscribe({
      next: (archivo) => {
        this.exportando.set(false);
        const enlace = document.createElement('a');
        enlace.href = URL.createObjectURL(archivo);
        enlace.download = 'prestamos.xlsx';
        enlace.click();
        URL.revokeObjectURL(enlace.href);
      },
      error: async (e: HttpErrorResponse) => {
        this.exportando.set(false);
        // Con responseType 'blob' el detalle del error también llega como archivo.
        const cuerpo = e.error instanceof Blob ? await e.error.text() : '';
        const detalle = cuerpo.startsWith('{') ? (JSON.parse(cuerpo) as { detail?: string }).detail : null;
        this.notificar.mostrar(detalle ?? leerError(e).mensaje);
      },
    });
  }
}
