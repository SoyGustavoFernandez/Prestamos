import { Component, effect, inject, input, signal, untracked } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { RouterLink } from '@angular/router';
import { Observable } from 'rxjs';

import { ApiService } from '../../core/api/api.service';
import { leerError } from '../../core/api/errores';
import { Cuota, Pago, PrestamoDetalle } from '../../core/api/models';
import { ConfigService } from '../../core/config.service';
import { BotonWhatsapp } from '../../shared/boton-whatsapp';
import { Dialogos } from '../../shared/dialogos';
import { Notificar } from '../../shared/notificar';
import { aPorcentaje } from '../../shared/numeros';
import { FechaHoraPipe, FechaPipe } from '../../shared/pipes/fecha.pipe';
import { MonedaPipe } from '../../shared/pipes/moneda.pipe';
import { recurso } from '../../shared/recurso';
import { Estado, EstadoCarga } from '../../shared/ui';
import { ContratoSeccion } from './contrato-seccion';

@Component({
  selector: 'app-prestamo-detalle',
  imports: [RouterLink, MatButtonModule, MatIconModule, BotonWhatsapp, FechaPipe, FechaHoraPipe, MonedaPipe, Estado, EstadoCarga, ContratoSeccion],
  templateUrl: './detalle.html',
})
export class PrestamoDetallePagina {
  private readonly api = inject(ApiService);
  private readonly dialogos = inject(Dialogos);
  private readonly notificar = inject(Notificar);
  readonly id = input.required<string>();
  protected readonly ocupado = signal(false);
  protected readonly porcentaje = aPorcentaje;
  protected readonly prestamo = recurso(() => this.api.prestamo(this.id()));

  constructor() {
    inject(ConfigService).obtener().subscribe({ error: () => undefined });
    // La ruta se reutiliza al navegar entre un préstamo y su renovación.
    effect(() => {
      this.id();
      untracked(() => {
        this.prestamo.datos.set(null);
        this.prestamo.recargar();
      });
    });
  }

  /** Refresca sin ocultar la pantalla. */
  protected refrescar() {
    this.api.prestamo(this.id()).subscribe({
      next: (p) => this.prestamo.datos.set(p),
      error: (e) => this.notificar.mostrar(leerError(e).mensaje),
    });
  }

  protected vigente(p: PrestamoDetalle) {
    return p.estado === 'Activo' || p.estado === 'Prorrogado';
  }

  protected conSaldo(c: Cuota) {
    return c.saldo > 0 && (c.estado === 'Pendiente' || c.estado === 'Parcial');
  }

  protected async anularPrestamo(p: PrestamoDetalle) {
    const r = await this.dialogos.pedir({
      titulo: `Anular préstamo ${p.codigo}`,
      mensaje: 'El préstamo y sus cuotas quedarán anulados. No se puede deshacer.',
      confirmar: 'Anular préstamo',
      motivo: true,
    });
    if (r) this.escribir(this.api.anularPrestamo(p.id, r.motivo, p.version), 'Préstamo anulado.');
  }

  protected async anularPago(p: PrestamoDetalle, pago: Pago) {
    const r = await this.dialogos.pedir({
      titulo: 'Anular pago',
      mensaje: 'Se revertirá la aplicación de este pago en las cuotas.',
      confirmar: 'Anular pago',
      motivo: true,
    });
    if (r) this.escribir(this.api.anularPago(p.id, pago.id, r.motivo, p.version), 'Pago anulado.');
  }

  protected async corregirFecha(p: PrestamoDetalle, cuota: Cuota) {
    const r = await this.dialogos.pedir({
      titulo: `Corregir fecha de la cuota ${cuota.numero}`,
      mensaje: 'Úselo solo para corregir errores de registro. Quedará en el historial.',
      confirmar: 'Guardar fecha',
      motivo: true,
      fecha: { actual: cuota.fechaVencimiento, minima: p.fechaEntrega },
    });
    if (!r) return;
    this.escribir(
      this.api.corregirFecha(p.id, cuota.id, {
        nuevaFecha: r.fecha,
        motivo: r.motivo,
        version: p.version,
      }),
      'Fecha corregida.',
    );
  }

  private escribir(peticion: Observable<PrestamoDetalle>, exito: string) {
    this.ocupado.set(true);
    peticion.subscribe({
      next: (p) => {
        this.ocupado.set(false);
        this.prestamo.datos.set(p);
        this.notificar.mostrar(exito);
      },
      error: (e) => {
        this.ocupado.set(false);
        const error = leerError(e);
        this.notificar.mostrar(error.errores['nuevaFecha']?.[0] ?? error.mensaje);
        if (error.code === 'concurrencia') this.refrescar();
      },
    });
  }
}
