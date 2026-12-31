import { Component, input } from '@angular/core';

import { CronogramaPreview } from '../../core/api/models';
import { FechaPipe } from '../../shared/pipes/fecha.pipe';
import { MonedaPipe } from '../../shared/pipes/moneda.pipe';

@Component({
  selector: 'app-cronograma-vista',
  imports: [FechaPipe, MonedaPipe],
  template: `
    @if (cronograma(); as c) {
      <section class="pagina" data-testid="cronograma-vista" aria-label="Vista previa del cronograma">
        <dl class="cifras">
          <div data-testid="previa-capital"><dt>Capital</dt><dd>{{ c.capital | moneda }}</dd></div>
          <div data-testid="previa-interes"><dt>Interés</dt><dd>{{ c.interesTotal | moneda }}</dd></div>
          <div data-testid="previa-total"><dt>Total</dt><dd>{{ c.total | moneda }}</dd></div>
          <div data-testid="previa-cuota"><dt>Cuota</dt><dd>{{ c.montoCuota | moneda }}</dd></div>
          <div data-testid="previa-ultima-cuota"><dt>Última cuota</dt><dd>{{ c.montoUltimaCuota | moneda }}</dd></div>
          <div data-testid="previa-efectivo"><dt>Efectivo a entregar</dt><dd>{{ c.efectivoEntregado | moneda }}</dd></div>
        </dl>
        <div class="marco" tabindex="0" role="region" aria-label="Cuotas">
        <table class="tabla compacta">
          <thead><tr><th>N.º</th><th>Vence</th><th>Capital</th><th>Interés</th><th>Monto</th></tr></thead>
          <tbody>
            @for (q of c.cuotas; track q.numero) {
              <tr data-testid="previa-fila">
                <td data-label="Cuota">{{ q.numero }}</td>
                <td data-label="Vence" class="num">{{ q.fechaVencimiento | fecha }}</td>
                <td data-label="Capital" class="num">{{ q.montoCapital | moneda }}</td>
                <td data-label="Interés" class="num">{{ q.montoInteres | moneda }}</td>
                <td data-label="Monto" class="num"><strong>{{ q.monto | moneda }}</strong></td>
              </tr>
            }
          </tbody>
        </table>
        </div>
      </section>
    }
  `,
  styles: `
    .marco {
      max-height: 60vh;
      overflow-y: auto;
    }
  `,
})
export class CronogramaVista {
  readonly cronograma = input.required<CronogramaPreview | null>();
}
