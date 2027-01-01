import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { Component, inject, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatSelectModule } from '@angular/material/select';

import { leerError } from '../../core/api/errores';
import { MonedaPipe } from '../../shared/pipes/moneda.pipe';
import { descargar, Notificar } from '../../shared/notificar';
import { recurso } from '../../shared/recurso';
import { EstadoCarga } from '../../shared/ui';

interface Mes {
  anio: number;
  mes: number;
  prestado: number;
  cobrado: number;
  interesCobrado: number;
}

interface ReporteAnual {
  anio: number;
  anios: number[];
  meses: Mes[];
}

import { AvisoLimite } from '../../shared/aviso-limite';

@Component({
  selector: 'app-reportes',
  imports: [AvisoLimite, MatButtonModule, MatIconModule, MatSelectModule, MonedaPipe, EstadoCarga],
  template: `
    <div class="pagina">
      <div class="cabecera">
        <h1>Reportes</h1>
        <button mat-flat-button type="button" data-testid="exportar-excel" [disabled]="exportando() || sinCupo()" (click)="exportar()">
          <mat-icon aria-hidden="true">download</mat-icon> Descargar Excel
        </button>
      </div>
      <app-aviso-limite recurso="exportacionesMes" (agotado)="sinCupo.set($event)" />
      <app-estado-carga [cargando]="datos.cargando()" [error]="datos.error()" (reintentar)="datos.recargar()" />
      @if (datos.datos(); as r) {
        <mat-form-field class="anio">
          <mat-label>Año</mat-label>
          <mat-select data-testid="reporte-anio" [value]="r.anio" (selectionChange)="elegir($event.value)">
            @for (a of r.anios; track a) {
              <mat-option [value]="a">{{ a }}</mat-option>
            }
          </mat-select>
        </mat-form-field>
        <dl class="cifras">
          <div data-testid="reporte-prestado"><dt>Prestado en {{ r.anio }}</dt><dd>{{ total(r.meses, 'prestado') | moneda }}</dd></div>
          <div data-testid="reporte-cobrado"><dt>Cobrado</dt><dd>{{ total(r.meses, 'cobrado') | moneda }}</dd></div>
          <div data-testid="reporte-interes"><dt>Interés cobrado</dt><dd>{{ total(r.meses, 'interesCobrado') | moneda }}</dd></div>
        </dl>
        <table class="tabla compacta">
          <thead><tr><th>Mes</th><th>Prestado</th><th>Cobrado</th><th>Interés cobrado</th></tr></thead>
          <tbody>
            @for (m of r.meses; track m.mes) {
              <tr data-testid="reporte-mes">
                <td data-label="Mes">{{ nombres[m.mes - 1] }}</td>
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
  styles: `
    .anio {
      max-width: 200px;
    }
  `,
})
export class Reportes {
  private readonly http = inject(HttpClient);
  private readonly notificar = inject(Notificar);
  protected readonly nombres = ['Enero', 'Febrero', 'Marzo', 'Abril', 'Mayo', 'Junio', 'Julio', 'Agosto', 'Setiembre', 'Octubre', 'Noviembre', 'Diciembre'];
  private readonly anio = signal<number | null>(null);
  protected readonly datos = recurso(() =>
    this.http.get<ReporteAnual>('/api/v1/reportes/anual', { params: this.anio() ? { anio: this.anio()! } : {} }),
  );
  protected readonly exportando = signal(false);
  protected readonly sinCupo = signal(false);

  constructor() {
    this.datos.recargar();
  }

  protected elegir(anio: number) {
    this.anio.set(anio);
    this.datos.recargar();
  }

  protected total(meses: Mes[], campo: 'prestado' | 'cobrado' | 'interesCobrado') {
    return meses.reduce((suma, m) => suma + Math.round(m[campo] * 100), 0) / 100;
  }

  protected exportar() {
    this.exportando.set(true);
    const anio = this.datos.datos()?.anio;
    this.http.post('/api/v1/reportes/excel', null, { responseType: 'blob', params: anio ? { anio } : {} }).subscribe({
      next: (archivo) => {
        this.exportando.set(false);
        descargar(archivo, `prestamos-${anio}.xlsx`);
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
