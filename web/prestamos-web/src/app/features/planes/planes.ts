import { HttpClient } from '@angular/common/http';
import { Component, computed, inject, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';

import { AuthService } from '../../core/auth/auth.service';
import { recurso } from '../../shared/recurso';
import { EstadoCarga } from '../../shared/ui';

interface Planes {
  precios: { precioMensual: number; precioAnual: number; yape: string; whatsapp: string };
  qr: string | null;
  limites: { prestamosActivos: number; contratos: number; exportacionesMes: number; diasResumen: number; cobradores: number; clientes: number };
}

const SIN_LIMITE = 999_999;

@Component({
  selector: 'app-planes',
  imports: [MatButtonModule, MatIconModule, EstadoCarga],
  template: `
    <div class="pagina">
      <header>
        <h1>Planes</h1>
        <p>Compare y elija.</p>
      </header>
      <app-estado-carga [cargando]="datos.cargando()" [error]="datos.error()" (reintentar)="datos.recargar()" />
      @if (datos.datos(); as d) {
        <div class="periodo" role="group" aria-label="Forma de pago">
          <button type="button" data-testid="periodo-mensual" [attr.aria-pressed]="!anual()" (click)="anual.set(false)">Mensual</button>
          <button type="button" data-testid="periodo-anual" [attr.aria-pressed]="anual()" (click)="anual.set(true)">
            Anual
            @if (mesesGratis() > 0) {
              <em>{{ mesesGratis() }} {{ mesesGratis() === 1 ? 'mes gratis' : 'meses gratis' }}</em>
            }
          </button>
        </div>
        <section class="caja">
          <table>
            <thead>
              <tr>
                <th><span class="oculto">Función</span></th>
                <th scope="col"><span class="plan">Gratuito</span><strong>S/ 0</strong></th>
                <th scope="col" class="pago" data-testid="plan-pago">
                  <span class="plan">De pago</span>
                  <strong>S/ {{ anual() ? d.precios.precioAnual : d.precios.precioMensual }}</strong>
                  <small>{{ anual() ? 'al año' : 'al mes' }}</small>
                </th>
              </tr>
            </thead>
            <tbody>
              @for (f of filas(); track f.nombre) {
                <tr>
                  <th scope="row">{{ f.nombre }}</th>
                  <td>{{ f.gratis }}</td>
                  <td class="pago">Sin límite</td>
                </tr>
              }
            </tbody>
            <tfoot>
              <tr>
                <td></td>
                <td>
                  @if (planActual() === 'Gratis') {
                    <span class="actual">Su plan actual</span>
                  }
                </td>
                <td class="pago">
                  @if (planActual() === 'Pago') {
                    <span class="actual">Su plan actual</span>
                  }
                  @if (d.precios.whatsapp) {
                    <a mat-flat-button [href]="enlace()" target="_blank" rel="noopener noreferrer" data-testid="quiero-plan">
                      {{ planActual() === 'Pago' ? 'Renovar' : 'Quiero este plan' }}
                    </a>
                  }
                </td>
              </tr>
            </tfoot>
          </table>
        </section>
        @if (d.qr) {
          <div class="qr">
            <img [src]="d.qr" alt="Código QR para pagar con Yape" data-testid="qr-pago" />
            <a mat-button [href]="d.qr" download="qr-yape" data-testid="qr-descargar">
              <mat-icon aria-hidden="true">download</mat-icon> Guardar QR
            </a>
            <p>Escanéelo con Yape, o guárdelo y ábralo desde Yape en este mismo celular.</p>
          </div>
        }
        <p class="pie">
          @if (d.precios.yape) {
            Pago por Yape al <strong>{{ d.precios.yape.slice(2) }}</strong>. Activamos su plan al recibir la constancia.
          } @else if (!d.precios.whatsapp) {
            Pronto podrá contratarlo desde aquí.
          }
        </p>
      }
    </div>
  `,
  styles: `
    .pagina {
      max-width: 760px;
      margin: 0 auto;
    }
    header,
    .pie {
      text-align: center;
    }
    header p,
    .pie {
      color: var(--mat-sys-on-surface-variant);
      margin: 0;
    }
    .qr {
      display: flex;
      flex-direction: column;
      align-items: center;
      gap: 4px;
      text-align: center;
    }
    .qr img {
      width: 240px;
      max-width: 100%;
      border-radius: 16px;
    }
    .qr p {
      margin: 0;
      color: var(--mat-sys-on-surface-variant);
    }
    .periodo {
      display: flex;
      gap: 2px;
      width: max-content;
      margin: 0 auto;
      padding: 4px;
      border-radius: 30px;
      background: var(--mat-sys-surface-container-highest);
    }
    .periodo button {
      min-height: var(--objetivo-tactil);
      padding: 0 18px;
      border: 0;
      border-radius: 26px;
      background: none;
      color: inherit;
      font: inherit;
      font-weight: 600;
      cursor: pointer;
    }
    .periodo button[aria-pressed='true'] {
      background: var(--mat-sys-surface-container-lowest);
      box-shadow: 0 2px 8px rgb(0 0 0 / 10%);
    }
    em {
      margin-left: 4px;
      color: var(--mat-sys-primary);
      font-size: 0.75rem;
      font-style: normal;
    }
    .caja {
      padding: 20px;
      border-radius: 20px;
      background: var(--mat-sys-surface-container-lowest);
    }
    table {
      width: 100%;
      table-layout: fixed;
      border-collapse: collapse;
    }
    th,
    td {
      padding: 13px 8px;
      text-align: center;
      vertical-align: middle;
    }
    th:first-child {
      width: 40%;
      font-weight: 500;
      text-align: left;
    }
    tbody tr {
      border-top: 1px solid var(--mat-sys-outline-variant);
    }
    .pago {
      background: var(--mat-sys-secondary-container);
    }
    thead .pago {
      border-radius: 14px 14px 0 0;
    }
    tfoot .pago {
      border-radius: 0 0 14px 14px;
    }
    tbody .pago {
      color: var(--mat-sys-primary);
      font-weight: 700;
    }
    .plan {
      display: block;
      font: var(--mat-sys-title-medium);
      font-weight: 700;
    }
    thead strong {
      display: block;
      font-size: 1.75rem;
      letter-spacing: -0.02em;
    }
    small {
      color: var(--mat-sys-on-surface-variant);
      font-weight: 400;
    }
    .actual {
      display: inline-block;
      margin-bottom: 6px;
      padding: 6px 14px;
      border-radius: 20px;
      background: var(--mat-sys-surface-container-highest);
      font: var(--mat-sys-label-medium);
      font-weight: 700;
    }
    .oculto {
      position: absolute;
      left: -9999px;
    }
    @media (max-width: 599px) {
      .caja {
        padding: 10px;
      }
      th,
      td {
        padding: 10px 4px;
        font-size: 0.8125rem;
      }
      thead strong {
        font-size: 1.25rem;
      }
      tfoot a {
        width: 100%;
        min-width: 0;
        padding: 4px;
        height: auto;
        font-size: 0.75rem;
      }
    }
  `,
})
export class PlanesPagina {
  private readonly http = inject(HttpClient);
  private readonly auth = inject(AuthService);
  protected readonly datos = recurso(() => this.http.get<Planes>('/api/v1/planes'));
  protected readonly anual = signal(false);
  protected readonly planActual = signal<'Gratis' | 'Pago' | null>(null);
  protected readonly mesesGratis = computed(() => {
    const p = this.datos.datos()?.precios;
    return p ? Math.max(0, Math.floor(12 - p.precioAnual / p.precioMensual)) : 0;
  });
  protected readonly filas = computed(() => {
    const l = this.datos.datos()?.limites;
    if (!l) return [];
    const t = (n: number, unidad = '') => (n >= SIN_LIMITE ? 'Sin límite' : `${n}${unidad}`);
    return [
      { nombre: 'Clientes activos', gratis: t(l.clientes) },
      { nombre: 'Préstamos activos', gratis: t(l.prestamosActivos) },
      { nombre: 'Contratos en PDF', gratis: t(l.contratos) },
      { nombre: 'Excel al mes', gratis: t(l.exportacionesMes) },
      { nombre: 'Resumen diario por correo', gratis: t(l.diasResumen, l.diasResumen === 1 ? ' día' : ' días') },
      { nombre: 'Cobradores', gratis: t(l.cobradores) },
    ];
  });
  protected readonly enlace = computed(() => {
    const numero = this.datos.datos()?.precios.whatsapp;
    const periodo = this.anual() ? 'anual' : 'mensual';
    const texto = `Hola, quiero el plan de pago ${periodo} para mi negocio ${this.auth.usuario()?.tenantNombre ?? ''}.`;
    return `https://wa.me/${numero}?text=${encodeURIComponent(texto)}`;
  });

  constructor() {
    this.datos.recargar();
    this.http.get<{ plan: 'Gratis' | 'Pago' }>('/api/v1/plan').subscribe({
      next: (p) => this.planActual.set(p.plan),
      error: () => undefined,
    });
  }
}
