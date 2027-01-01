import { HttpClient } from '@angular/common/http';
import { Component, inject, input, OnInit, output, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { RouterLink } from '@angular/router';

type Recurso = 'prestamosActivos' | 'contratos' | 'exportacionesMes' | 'cobradores' | 'clientes';

interface MiPlan {
  plan: 'Gratis' | 'Pago';
  limites: Record<Recurso, number>;
  uso: Record<Recurso, number>;
}

const NOMBRES: Record<Recurso, [string, string]> = {
  prestamosActivos: ['préstamo activo', 'préstamos activos'],
  contratos: ['contrato en PDF', 'contratos en PDF'],
  exportacionesMes: ['exportación este mes', 'exportaciones este mes'],
  cobradores: ['cobrador', 'cobradores'],
  clientes: ['cliente activo', 'clientes activos'],
};

/**
 * Avisa del tope del plan al entrar, antes de que el usuario llene nada. La API es quien lo hace cumplir:
 * si esta consulta falla, no se muestra nada y el intento se rechaza igual.
 */
@Component({
  selector: 'app-aviso-limite',
  imports: [RouterLink, MatButtonModule, MatIconModule],
  template: `
    @if (mensaje(); as m) {
      <div class="limite" [class.agotado]="m.agotado" role="status" data-testid="aviso-limite">
        <mat-icon aria-hidden="true">{{ m.agotado ? 'lock' : 'info' }}</mat-icon>
        <p>{{ m.texto }}</p>
        <a mat-flat-button routerLink="/planes">Ver planes</a>
      </div>
    }
  `,
  styles: `
    .limite {
      display: flex;
      flex-wrap: wrap;
      align-items: center;
      gap: 12px;
      padding: 16px;
      border-radius: 18px;
      background: var(--mat-sys-secondary-container);
      color: var(--mat-sys-on-secondary-container);
    }
    .limite.agotado {
      background: #fff4e0;
      color: var(--estado-hoy);
    }
    p {
      flex: 1 1 220px;
      margin: 0;
    }
  `,
})
export class AvisoLimite implements OnInit {
  private readonly http = inject(HttpClient);
  readonly recurso = input.required<Recurso>();
  /** true si ya no puede crear más. */
  readonly agotado = output<boolean>();
  protected readonly mensaje = signal<{ texto: string; agotado: boolean } | null>(null);

  ngOnInit() {
    this.http.get<MiPlan>('/api/v1/plan').subscribe({
      next: (d) => this.evaluar(d),
      error: () => undefined,
    });
  }

  private evaluar(d: MiPlan) {
    const tope = d.limites[this.recurso()];
    const quedan = tope - d.uso[this.recurso()];
    const [uno, varios] = NOMBRES[this.recurso()];
    // Se avisa cuando ya no queda o queda poco.
    if (d.plan === 'Pago' || quedan > Math.min(3, Math.max(1, Math.floor(tope / 5)))) return;
    const agotado = quedan <= 0;
    this.mensaje.set({
      agotado,
      texto: agotado
        ? `Llegó al límite de su plan gratuito: ${tope} ${tope === 1 ? uno : varios}.`
        : `Le ${quedan === 1 ? 'queda' : 'quedan'} ${quedan} ${quedan === 1 ? uno : varios} en su plan gratuito.`,
    });
    this.agotado.emit(agotado);
  }
}
