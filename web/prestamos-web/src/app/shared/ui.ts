import { Component, input, output } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';

import { ErrorApi } from '../core/api/errores';

/** Estados de carga y error de una pantalla. */
@Component({
  selector: 'app-estado-carga',
  imports: [MatButtonModule, MatIconModule, MatProgressSpinnerModule],
  template: `
    @if (cargando()) {
      <div class="centro" data-testid="estado-cargando" role="status">
        <mat-spinner diameter="40" aria-label="Cargando" />
        <span>Cargando…</span>
      </div>
    } @else if (error(); as e) {
      <div class="centro" data-testid="estado-error" role="alert">
        <mat-icon aria-hidden="true">error_outline</mat-icon>
        <p>{{ e.mensaje }}</p>
        <button mat-stroked-button type="button" data-testid="reintentar" (click)="reintentar.emit()">
          Reintentar
        </button>
      </div>
    }
  `,
})
export class EstadoCarga {
  readonly cargando = input(false);
  readonly error = input<ErrorApi | null>(null);
  readonly reintentar = output<void>();
}

const TONOS: Record<string, [string, string, string]> = {
  Activo: ['proximo', 'schedule', 'Activo'],
  Prorrogado: ['hoy', 'update', 'Prorrogado'],
  Cancelado: ['pagado', 'check_circle', 'Cancelado'],
  Renovado: ['neutro', 'autorenew', 'Renovado'],
  Anulado: ['neutro', 'block', 'Anulado'],
  Pendiente: ['proximo', 'schedule', 'Pendiente'],
  Parcial: ['hoy', 'timelapse', 'Parcial'],
  Pagada: ['pagado', 'check_circle', 'Pagada'],
  Prorrogada: ['neutro', 'update', 'Prorrogada'],
  Anulada: ['neutro', 'block', 'Anulada'],
  Vencido: ['vencido', 'warning', 'Vencido'],
  Vencida: ['vencido', 'warning', 'Vencida'],
  Hoy: ['hoy', 'today', 'Vence hoy'],
  Proximo: ['proximo', 'event', 'Próximo'],
  Inactivo: ['neutro', 'block', 'Inactivo'],
};

/** Etiqueta de estado: color más texto e ícono. */
@Component({
  selector: 'app-estado',
  imports: [MatIconModule],
  template: `
    <span class="chip chip-{{ tono()[0] }}">
      <mat-icon aria-hidden="true">{{ tono()[1] }}</mat-icon>{{ texto() || tono()[2] }}
    </span>
  `,
})
export class Estado {
  readonly valor = input.required<string>();
  readonly texto = input('');
  protected tono() {
    return TONOS[this.valor()] ?? ['neutro', 'info', this.valor()];
  }
}

/** Mensaje de error general de un formulario. */
@Component({
  selector: 'app-aviso',
  imports: [MatIconModule],
  template: `
    @if (mensajes().length) {
      <div class="aviso" role="alert" data-testid="error-formulario">
        <mat-icon aria-hidden="true">error_outline</mat-icon>
        <div>
          @for (m of mensajes(); track m) {
            <p>{{ m }}</p>
          }
        </div>
      </div>
    }
  `,
})
export class Aviso {
  readonly mensajes = input<string[]>([]);
}

@Component({
  selector: 'app-paginador',
  imports: [MatButtonModule, MatIconModule],
  template: `
    @if (total() > pageSize()) {
      <nav class="paginador" aria-label="Paginación">
        <button
          mat-icon-button
          type="button"
          aria-label="Página anterior"
          data-testid="pagina-anterior"
          [disabled]="page() <= 1"
          (click)="cambiar.emit(page() - 1)"
        >
          <mat-icon>chevron_left</mat-icon>
        </button>
        <span>Página {{ page() }} de {{ paginas() }}</span>
        <button
          mat-icon-button
          type="button"
          aria-label="Página siguiente"
          data-testid="pagina-siguiente"
          [disabled]="page() >= paginas()"
          (click)="cambiar.emit(page() + 1)"
        >
          <mat-icon>chevron_right</mat-icon>
        </button>
      </nav>
    }
  `,
})
export class Paginador {
  readonly page = input.required<number>();
  readonly pageSize = input.required<number>();
  readonly total = input.required<number>();
  readonly cambiar = output<number>();
  protected paginas() {
    return Math.max(1, Math.ceil(this.total() / this.pageSize()));
  }
}
