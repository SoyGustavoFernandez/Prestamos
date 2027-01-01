import { Component, inject, input, output, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { Observable } from 'rxjs';

import { ApiService } from '../../core/api/api.service';
import { leerError } from '../../core/api/errores';
import { PrestamoDetalle } from '../../core/api/models';
import { Dialogos } from '../../shared/dialogos';
import { descargar, Notificar } from '../../shared/notificar';
import { FechaHoraPipe } from '../../shared/pipes/fecha.pipe';

const TIPOS: Record<string, string> = {
  'application/pdf': 'pdf',
  'image/jpeg': 'jpg',
  'image/png': 'png',
  'image/webp': 'webp',
};

import { AvisoLimite } from '../../shared/aviso-limite';

@Component({
  selector: 'app-contrato-seccion',
  imports: [AvisoLimite, MatButtonModule, MatIconModule, FechaHoraPipe],
  template: `
    @let p = prestamo();
    @let c = p.contrato;
    <section class="tarjeta" data-testid="contrato">
      <h2>Contrato</h2>
      <p data-testid="contrato-estado">
        @if (c?.tienePdfGenerado) { PDF generado el {{ c!.generadoEn | fechaHora }}. }
        @else { Sin PDF generado. }
        @if (c?.tieneArchivoFirmado) { Firmado adjuntado el {{ c!.adjuntadoEn | fechaHora }}. }
        @else { Sin contrato firmado. }
      </p>
      @if (p.estado !== 'Anulado' && !c?.tienePdfGenerado) {
        <app-aviso-limite recurso="contratos" (agotado)="sinCupo.set($event)" />
      }
      <div class="acciones">
        @if (p.estado !== 'Anulado') {
          <button mat-stroked-button type="button" data-testid="contrato-generar" [disabled]="ocupado() || (sinCupo() && !c?.tienePdfGenerado)" (click)="generar()">
            {{ c?.tienePdfGenerado ? 'Volver a generar' : 'Generar PDF' }}
          </button>
        }
        @if (c?.tienePdfGenerado) {
          <button mat-stroked-button type="button" data-testid="contrato-descargar" (click)="bajarPdf()">
            <mat-icon aria-hidden="true">download</mat-icon> Descargar PDF
          </button>
        }
        <input #archivo type="file" hidden accept="application/pdf,image/jpeg,image/png,image/webp" data-testid="contrato-archivo" aria-label="Contrato firmado" (change)="subir(archivo)" />
        <button mat-stroked-button type="button" data-testid="contrato-adjuntar" [disabled]="ocupado()" (click)="adjuntar(archivo)">
          <mat-icon aria-hidden="true">upload_file</mat-icon>
          {{ c?.tieneArchivoFirmado ? 'Reemplazar firmado' : 'Adjuntar firmado' }}
        </button>
        @if (c?.tieneArchivoFirmado) {
          <button mat-stroked-button type="button" data-testid="contrato-descargar-firmado" (click)="bajarFirmado()">
            <mat-icon aria-hidden="true">download</mat-icon> Descargar firmado
          </button>
        }
      </div>
    </section>
  `,
})
export class ContratoSeccion {
  private readonly api = inject(ApiService);
  private readonly dialogos = inject(Dialogos);
  private readonly notificar = inject(Notificar);
  readonly prestamo = input.required<PrestamoDetalle>();
  readonly cambiado = output<void>();
  protected readonly ocupado = signal(false);
  protected readonly sinCupo = signal(false);

  protected async generar() {
    if (this.prestamo().contrato?.tienePdfGenerado) {
      const ok = await this.dialogos.pedir({
        titulo: 'Volver a generar',
        mensaje: 'El PDF actual será reemplazado por uno con la plantilla vigente.',
        confirmar: 'Generar',
      });
      if (!ok) return;
    }
    this.enviar(this.api.generarContrato(this.prestamo().id), 'Contrato generado.');
  }

  protected async adjuntar(entrada: HTMLInputElement) {
    if (this.prestamo().contrato?.tieneArchivoFirmado) {
      const ok = await this.dialogos.pedir({
        titulo: 'Reemplazar firmado',
        mensaje: 'El contrato firmado actual será reemplazado.',
        confirmar: 'Elegir archivo',
      });
      if (!ok) return;
    }
    entrada.click();
  }

  protected subir(entrada: HTMLInputElement) {
    const archivo = entrada.files?.[0];
    entrada.value = '';
    if (!archivo) return;
    if (archivo.size > 10 * 1024 * 1024) {
      this.notificar.mostrar('El archivo supera los 10 MB.');
      return;
    }
    this.enviar(this.api.subirFirmado(this.prestamo().id, archivo), 'Contrato firmado adjuntado.');
  }

  protected bajarPdf() {
    this.api.contratoPdf(this.prestamo().id).subscribe({
      next: (b) => descargar(b, `contrato-${this.prestamo().codigo}.pdf`),
      error: (e) => this.notificar.mostrar(leerError(e).mensaje),
    });
  }

  protected bajarFirmado() {
    this.api.contratoFirmado(this.prestamo().id).subscribe({
      next: (b) =>
        descargar(b, `contrato-firmado-${this.prestamo().codigo}.${TIPOS[b.type] ?? 'bin'}`),
      error: (e) => this.notificar.mostrar(leerError(e).mensaje),
    });
  }

  private enviar(peticion: Observable<unknown>, exito: string) {
    this.ocupado.set(true);
    peticion.subscribe({
      next: () => {
        this.ocupado.set(false);
        this.notificar.mostrar(exito);
        this.cambiado.emit();
      },
      error: (e) => {
        this.ocupado.set(false);
        this.notificar.mostrar(leerError(e).mensaje);
      },
    });
  }
}
