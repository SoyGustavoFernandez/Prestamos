import { Component, inject, input, output, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';

import { ApiService } from '../core/api/api.service';
import { leerError } from '../core/api/errores';
import { Notificar } from './notificar';

/**
 * La pestaña se abre dentro del gesto del usuario y recibe la URL al responder la API,
 * para que el navegador no la bloquee. Si aun así la bloquea, se ofrece un enlace.
 */
@Component({
  selector: 'app-boton-whatsapp',
  imports: [MatButtonModule, MatIconModule],
  template: `
    @if (enlace(); as url) {
      <a mat-stroked-button [href]="url" target="_blank" rel="noopener noreferrer" data-testid="whatsapp-enlace">
        <mat-icon aria-hidden="true">open_in_new</mat-icon> Abrir WhatsApp
      </a>
    } @else {
      <button
        mat-stroked-button
        type="button"
        data-testid="whatsapp"
        [class.compacto]="compacto()"
        [attr.title]="compacto() ? 'WhatsApp' : null"
        [disabled]="enviando()"
        (click)="abrir()"
      >
        <mat-icon aria-hidden="true">chat</mat-icon> <span class="texto">WhatsApp</span>
      </button>
    }
  `,
  styles: `
    .compacto {
      min-width: 44px;
      padding: 0 10px;
    }
    .compacto mat-icon {
      margin: 0;
    }
    .compacto .texto {
      position: absolute;
      width: 1px;
      height: 1px;
      overflow: hidden;
      clip-path: inset(50%);
      white-space: nowrap;
    }
  `,
})
export class BotonWhatsapp {
  readonly compacto = input(false);
  private readonly api = inject(ApiService);
  private readonly notificar = inject(Notificar);
  readonly prestamoId = input.required<string>();
  readonly cuotaId = input.required<string>();
  readonly abierto = output<void>();
  protected readonly enviando = signal(false);
  protected readonly enlace = signal<string | null>(null);

  protected abrir() {
    const pestana = window.open('', '_blank');
    if (pestana) pestana.opener = null;
    this.enviando.set(true);
    this.api.recordatorio(this.prestamoId(), this.cuotaId()).subscribe({
      next: ({ url }) => {
        this.enviando.set(false);
        if (!url.startsWith('https://wa.me/')) {
          pestana?.close();
          this.notificar.mostrar('El enlace de WhatsApp recibido no es válido.');
          return;
        }
        if (pestana) pestana.location.href = url;
        else this.enlace.set(url);
        this.abierto.emit();
      },
      error: (e) => {
        pestana?.close();
        this.enviando.set(false);
        this.notificar.mostrar(leerError(e).mensaje);
      },
    });
  }
}
