import { Component, inject, input, OnInit, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { RouterLink } from '@angular/router';

import { ApiService } from '../../core/api/api.service';
import { leerError } from '../../core/api/errores';
import { ClienteDetalle } from '../../core/api/models';
import { Dialogos } from '../../shared/dialogos';
import { Notificar } from '../../shared/notificar';
import { MonedaPipe } from '../../shared/pipes/moneda.pipe';
import { recurso } from '../../shared/recurso';
import { Estado, EstadoCarga } from '../../shared/ui';
import { PrestamosTabla } from '../prestamos/resumen-tabla';

import { AsignarCobrador } from './asignar-cobrador';

@Component({
  selector: 'app-cliente-detalle',
  imports: [AsignarCobrador, RouterLink, MatButtonModule, MonedaPipe, Estado, EstadoCarga, PrestamosTabla],
  template: `
    <div class="pagina">
      <app-estado-carga [cargando]="cliente.cargando()" [error]="cliente.error()" (reintentar)="cliente.recargar()" />
      @if (cliente.datos(); as c) {
        <div class="cabecera">
          <h1 data-testid="cliente-titulo">{{ c.nombreCompleto }}</h1>
          @if (!c.activo) { <app-estado valor="Inactivo" /> }
        </div>
        <div class="acciones">
          @if (c.activo) {
            <a mat-flat-button routerLink="/prestamos/nuevo" [queryParams]="{ clienteId: c.id }" data-testid="cliente-nuevo-prestamo">Nuevo préstamo</a>
          }
          <a mat-stroked-button [routerLink]="['/clientes', c.id, 'editar']" data-testid="cliente-editar">Editar</a>
          <button mat-stroked-button type="button" data-testid="cliente-activar" [disabled]="ocupado()" (click)="cambiarEstado(c)">
            {{ c.activo ? 'Desactivar' : 'Activar' }}
          </button>
        </div>
        <app-asignar-cobrador [clienteId]="c.id" />
        <dl class="cifras">
          <div><dt>Préstamos vigentes</dt><dd>{{ c.totales.prestamosVigentes }} de {{ c.totales.prestamosTotales }}</dd></div>
          <div data-testid="cliente-saldo"><dt>Saldo pendiente</dt><dd>{{ c.totales.saldoPendiente | moneda }}</dd></div>
          <div><dt>Capital pendiente</dt><dd>{{ c.totales.capitalPendiente | moneda }}</dd></div>
          <div><dt>Monto vencido</dt><dd>{{ c.totales.montoVencido | moneda }}</dd></div>
        </dl>
        <section class="tarjeta">
          <h2>Datos</h2>
          <dl class="datos">
            <dt>DNI</dt><dd>{{ c.dni ?? '—' }}</dd>
            <dt>Celular</dt><dd>{{ c.telefono }}</dd>
            <dt>Dirección</dt><dd>{{ c.direccion ?? '—' }}</dd>
            <dt>Referencia</dt><dd>{{ c.referencia ?? '—' }}</dd>
            <dt>Notas</dt><dd>{{ c.notas ?? '—' }}</dd>
          </dl>
        </section>
        <section>
          <h2>Préstamos</h2>
          @if (c.prestamos.length) {
            <app-prestamos-tabla [prestamos]="c.prestamos" />
          } @else {
            <p class="vacio" data-testid="estado-vacio">Este cliente aún no tiene préstamos.</p>
          }
        </section>
      }
    </div>
  `,
  styles: `
    .datos { display: grid; grid-template-columns: auto minmax(0, 1fr); gap: 4px 16px; margin: 0; }
    dd { margin: 0; }
    dt { color: var(--mat-sys-on-surface-variant); }
  `,
})
export class ClienteDetallePagina implements OnInit {
  private readonly api = inject(ApiService);
  private readonly dialogos = inject(Dialogos);
  private readonly notificar = inject(Notificar);
  readonly id = input.required<string>();
  protected readonly ocupado = signal(false);
  protected readonly cliente = recurso(() => this.api.cliente(this.id()));

  ngOnInit() {
    this.cliente.recargar();
  }

  protected async cambiarEstado(c: ClienteDetalle) {
    if (c.activo) {
      const ok = await this.dialogos.pedir({
        titulo: 'Desactivar cliente',
        mensaje: 'No se podrán crear préstamos nuevos para este cliente.',
        confirmar: 'Desactivar',
      });
      if (!ok) return;
    }
    this.ocupado.set(true);
    this.api.activarCliente(c.id, !c.activo).subscribe({
      next: () => {
        this.ocupado.set(false);
        this.cliente.recargar();
      },
      error: (e) => {
        this.ocupado.set(false);
        this.notificar.mostrar(leerError(e).mensaje);
      },
    });
  }
}
