import { HttpClient } from '@angular/common/http';
import { Component, inject, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';

import { leerError } from '../../core/api/errores';
import { Notificar } from '../../shared/notificar';

@Component({
  selector: 'app-qr-yape',
  imports: [MatButtonModule, MatIconModule],
  template: `
    <section class="tarjeta">
      <h2>Código QR de Yape</h2>
      <p>Sus clientes lo verán en «Planes». PNG o JPG de hasta 500 KB.</p>
      @if (qr(); as imagen) {
        <img [src]="imagen" alt="QR de Yape publicado" data-testid="qr-actual" />
      }
      <input #archivo type="file" hidden accept="image/png,image/jpeg" data-testid="qr-archivo" aria-label="Imagen del QR" (change)="subir(archivo)" />
      <div class="acciones">
        <button mat-stroked-button type="button" (click)="archivo.click()">
          <mat-icon aria-hidden="true">qr_code_2</mat-icon> {{ qr() ? 'Cambiar QR' : 'Subir QR' }}
        </button>
        @if (qr()) {
          <button mat-button type="button" (click)="guardar(null)">Quitar</button>
        }
      </div>
    </section>
  `,
  styles: `
    img {
      display: block;
      width: 220px;
      max-width: 100%;
      margin-bottom: 12px;
      border-radius: 12px;
    }
  `,
})
export class QrYape {
  private readonly http = inject(HttpClient);
  private readonly notificar = inject(Notificar);
  protected readonly qr = signal<string | null>(null);

  constructor() {
    this.cargar();
  }

  protected subir(entrada: HTMLInputElement) {
    const archivo = entrada.files?.[0];
    entrada.value = '';
    if (!archivo) return;
    if (archivo.size > 500 * 1024) {
      this.notificar.mostrar('La imagen supera los 500 KB.');
      return;
    }
    const lector = new FileReader();
    lector.onload = () => this.guardar(String(lector.result).split(',')[1]);
    lector.readAsDataURL(archivo);
  }

  protected guardar(imagen: string | null) {
    this.http.put<void>('/api/v1/dueno/qr', { imagen }).subscribe({
      next: () => {
        this.notificar.mostrar(imagen ? 'QR publicado.' : 'QR quitado.');
        this.cargar();
      },
      error: (e) => this.notificar.mostrar(leerError(e).mensaje),
    });
  }

  private cargar() {
    this.http.get<{ qr: string | null }>('/api/v1/planes').subscribe((p) => this.qr.set(p.qr));
  }
}
