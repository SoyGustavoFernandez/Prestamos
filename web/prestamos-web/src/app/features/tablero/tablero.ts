import { Component, computed, inject } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { RouterLink } from '@angular/router';

import { ApiService } from '../../core/api/api.service';
import { ConfigService } from '../../core/config.service';
import { BotonWhatsapp } from '../../shared/boton-whatsapp';
import { FechaPipe } from '../../shared/pipes/fecha.pipe';
import { MonedaPipe } from '../../shared/pipes/moneda.pipe';
import { recurso } from '../../shared/recurso';
import { Estado, EstadoCarga } from '../../shared/ui';

@Component({
  selector: 'app-tablero',
  imports: [RouterLink, MatButtonModule, MatIconModule, BotonWhatsapp, FechaPipe, MonedaPipe, Estado, EstadoCarga],
  template: `
    <div class="pagina">
      <div class="cabecera">
        <h1>Tablero @if (tablero.datos(); as t) { · {{ t.fecha | fecha }} }</h1>
        <a mat-stroked-button routerLink="/prestamos" data-testid="ver-prestamos">Todos los préstamos</a>
      </div>
      <app-estado-carga [cargando]="tablero.cargando()" [error]="tablero.error()" (reintentar)="tablero.recargar()" />
      @if (tablero.datos(); as t) {
        <dl class="cifras">
          <div data-testid="total-por-cobrar-hoy"><dt>Por cobrar hoy</dt><dd>{{ t.totales.porCobrarHoy | moneda }}</dd></div>
          <div data-testid="total-vencido"><dt>Total vencido</dt><dd>{{ t.totales.totalVencido | moneda }}</dd></div>
          <div data-testid="total-cobrado-hoy"><dt>Cobrado hoy</dt><dd>{{ t.totales.cobradoHoy | moneda }}</dd></div>
          <div data-testid="total-capital-calle"><dt>Capital en la calle</dt><dd>{{ t.totales.capitalEnLaCalle | moneda }}</dd></div>
        </dl>
        @for (s of secciones(); track s.id) {
          <section [attr.data-testid]="'seccion-' + s.id" [attr.aria-labelledby]="'titulo-' + s.id">
            <h2 [id]="'titulo-' + s.id">{{ s.titulo }} ({{ s.items.length }})</h2>
            @if (s.items.length) {
              <table class="tabla compacta">
                <thead>
                  <tr><th>Cliente</th><th>Cuota</th><th>Vence</th><th>Monto</th><th>Saldo</th><th>Estado</th><th>Acciones</th></tr>
                </thead>
                <tbody>
                  @for (i of s.items; track i.cuotaId) {
                    <tr data-testid="cobro">
                      <td data-label="Cliente" class="principal">
                        <a class="enlace" [routerLink]="['/prestamos', i.prestamoId]" data-testid="cobro-cliente">{{ i.clienteNombre }}</a>
                      </td>
                      <td data-label="Cuota" class="num">{{ i.numeroCuota }}/{{ i.totalCuotas }}</td>
                      <td data-label="Vence" class="num">{{ i.fechaVencimiento | fecha }}</td>
                      <td data-label="Monto" class="num">{{ i.monto | moneda }}</td>
                      <td data-label="Saldo" class="num"><strong data-testid="cobro-saldo">{{ i.saldo | moneda }}</strong></td>
                      <td data-label="Estado">
                        <app-estado [valor]="s.estado" [texto]="i.diasAtraso > 0 ? i.diasAtraso + (i.diasAtraso === 1 ? ' día de atraso' : ' días de atraso') : ''" />
                      </td>
                      <td class="acciones">
                        <a mat-flat-button [routerLink]="['/prestamos', i.prestamoId, 'pagar']" [queryParams]="{ volver: 'tablero' }" data-testid="cobro-pagar">
                          <mat-icon aria-hidden="true">payments</mat-icon> Registrar pago
                        </a>
                        <app-boton-whatsapp [prestamoId]="i.prestamoId" [cuotaId]="i.cuotaId" />
                      </td>
                    </tr>
                  }
                </tbody>
              </table>
            } @else {
              <p class="vacio" data-testid="estado-vacio">{{ s.vacio }}</p>
            }
          </section>
        }
      }
    </div>
  `,
})
export class TableroPagina {
  private readonly api = inject(ApiService);
  protected readonly tablero = recurso(() => this.api.tablero());
  protected readonly secciones = computed(() => {
    const t = this.tablero.datos();
    if (!t) return [];
    return [
      { id: 'vencidos', titulo: 'Vencidos', estado: 'Vencido', items: t.vencidos, vacio: 'No hay cuotas vencidas.' },
      { id: 'hoy', titulo: 'Hoy', estado: 'Hoy', items: t.hoy, vacio: 'No hay cobros para hoy.' },
      { id: 'proximos', titulo: 'Próximos 7 días', estado: 'Proximo', items: t.proximos, vacio: 'No hay cobros en los próximos 7 días.' },
    ];
  });

  constructor() {
    inject(ConfigService).obtener().subscribe({ error: () => undefined });
    this.tablero.recargar();
  }
}
