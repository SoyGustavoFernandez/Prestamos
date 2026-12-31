import { Component, input } from '@angular/core';
import { RouterLink } from '@angular/router';

import { PrestamoResumen } from '../../core/api/models';
import { FechaPipe } from '../../shared/pipes/fecha.pipe';
import { MonedaPipe } from '../../shared/pipes/moneda.pipe';
import { Estado } from '../../shared/ui';

@Component({
  selector: 'app-prestamos-tabla',
  imports: [RouterLink, FechaPipe, MonedaPipe, Estado],
  template: `
    <table class="tabla compacta">
      <thead>
        <tr>
          <th>Código</th><th>Cliente</th><th>Modalidad</th><th>Entrega</th><th>Total</th>
          <th>Saldo</th><th>Cuotas</th><th>Próximo</th><th>Estado</th>
        </tr>
      </thead>
      <tbody>
        @for (p of prestamos(); track p.id) {
          <tr data-testid="prestamo-fila">
            <td data-label="Código" class="num"><a class="enlace" [routerLink]="['/prestamos', p.id]" data-testid="prestamo-enlace">{{ p.codigo }}</a></td>
            <td data-label="Cliente">{{ p.clienteNombre }}</td>
            <td data-label="Modalidad">{{ p.modalidad === 'FechaLibre' ? 'Fecha libre' : p.modalidad }}</td>
            <td data-label="Entrega" class="num">{{ p.fechaEntrega | fecha }}</td>
            <td data-label="Total" class="num">{{ p.total | moneda }}</td>
            <td data-label="Saldo" class="num"><strong>{{ p.saldoPendiente | moneda }}</strong></td>
            <td data-label="Cuotas pagadas" class="num">{{ p.cuotasPagadas }}/{{ p.totalCuotas }}</td>
            <td data-label="Próximo vence" class="num">{{ (p.proximoVencimiento | fecha) || '—' }}</td>
            <td data-label="Estado">
              <span>
                <app-estado [valor]="p.estado" />
                @if (p.estaAtrasado) { <app-estado valor="Vencido" [texto]="'Atraso ' + p.diasAtraso + ' d'" /> }
              </span>
            </td>
          </tr>
        }
      </tbody>
    </table>
  `,
})
export class PrestamosTabla {
  readonly prestamos = input.required<PrestamoResumen[]>();
}
