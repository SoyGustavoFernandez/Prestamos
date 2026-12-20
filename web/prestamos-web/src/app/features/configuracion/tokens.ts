import { Component, inject, signal } from '@angular/core';
import {
  FormControl,
  FormGroup,
  FormGroupDirective,
  ReactiveFormsModule,
  Validators,
} from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatInputModule } from '@angular/material/input';
import { RouterLink } from '@angular/router';

import { ApiService } from '../../core/api/api.service';
import { leerError } from '../../core/api/errores';
import { TokenApi } from '../../core/api/models';
import { ConfigService } from '../../core/config.service';
import { Dialogos } from '../../shared/dialogos';
import { mensajeError } from '../../shared/formularios';
import { Notificar } from '../../shared/notificar';
import { FechaHoraPipe } from '../../shared/pipes/fecha.pipe';
import { recurso } from '../../shared/recurso';
import { Estado, EstadoCarga } from '../../shared/ui';

@Component({
  selector: 'app-config-tokens',
  imports: [ReactiveFormsModule, RouterLink, MatButtonModule, MatInputModule, FechaHoraPipe, Estado, EstadoCarga],
  template: `
    <div class="pagina">
      <a class="enlace" routerLink="/configuracion">← Configuración</a>
      <h1>Tokens de API</h1>
      <p>Permiten a una herramienta externa leer su resumen diario. Solo lectura.</p>
      <form class="acciones" [formGroup]="form" #directiva="ngForm" (ngSubmit)="crear(directiva)">
        <mat-form-field>
          <mat-label>Nombre del token</mat-label>
          <input matInput formControlName="nombre" maxlength="100" data-testid="token-nombre" />
          <mat-error>{{ error(form.controls.nombre) }}</mat-error>
        </mat-form-field>
        <button mat-flat-button type="submit" data-testid="token-crear" [disabled]="ocupado()">Crear token</button>
      </form>
      @if (nuevo(); as t) {
        <section class="tarjeta" role="status">
          <h2>Copie el token ahora: no se volverá a mostrar</h2>
          <p><code data-testid="token-valor">{{ t }}</code></p>
          <div class="acciones">
            <button mat-stroked-button type="button" (click)="copiar(t)">Copiar</button>
            <button mat-button type="button" (click)="nuevo.set(null)">Ya lo guardé</button>
          </div>
        </section>
      }
      <app-estado-carga [cargando]="tokens.cargando()" [error]="tokens.error()" (reintentar)="tokens.recargar()" />
      @if (tokens.datos(); as lista) {
        @if (lista.length) {
          <table class="tabla">
            <thead><tr><th>Nombre</th><th>Prefijo</th><th>Creado</th><th>Último uso</th><th>Estado</th><th>Acciones</th></tr></thead>
            <tbody>
              @for (t of lista; track t.id) {
                <tr data-testid="token-fila">
                  <td data-label="Nombre">{{ t.nombre }}</td>
                  <td data-label="Prefijo">{{ t.prefijo }}…</td>
                  <td data-label="Creado">{{ t.creadoEn | fechaHora }}</td>
                  <td data-label="Último uso">{{ (t.ultimoUsoEn | fechaHora) || 'Nunca' }}</td>
                  <td data-label="Estado">
                    @if (t.revocadoEn) { <app-estado valor="Anulado" texto="Revocado" /> }
                    @else { <app-estado valor="Pagada" texto="Vigente" /> }
                  </td>
                  <td class="acciones">
                    @if (!t.revocadoEn) {
                      <button mat-button type="button" data-testid="token-revocar" (click)="revocar(t)">Revocar</button>
                    }
                  </td>
                </tr>
              }
            </tbody>
          </table>
        } @else {
          <p class="vacio" data-testid="estado-vacio">Aún no hay tokens.</p>
        }
      }
    </div>
  `,
  styles: `
    code {
      overflow-wrap: anywhere;
    }
  `,
})
export class ConfigTokens {
  private readonly api = inject(ApiService);
  private readonly dialogos = inject(Dialogos);
  private readonly notificar = inject(Notificar);
  protected readonly error = mensajeError;
  protected readonly ocupado = signal(false);
  protected readonly nuevo = signal<string | null>(null);
  protected readonly tokens = recurso(() => this.api.tokens());
  protected readonly form = new FormGroup({
    nombre: new FormControl('', {
      nonNullable: true,
      validators: [Validators.required, Validators.maxLength(100)],
    }),
  });

  constructor() {
    inject(ConfigService).obtener().subscribe({ error: () => undefined });
    this.tokens.recargar();
  }

  protected crear(directiva: FormGroupDirective) {
    const nombre = this.form.controls.nombre.value.trim();
    if (this.form.invalid || !nombre || this.ocupado()) return;
    this.ocupado.set(true);
    this.api.crearToken(nombre).subscribe({
      next: (t) => {
        this.ocupado.set(false);
        this.nuevo.set(t.token);
        directiva.resetForm();
        this.tokens.recargar();
      },
      error: (e) => {
        this.ocupado.set(false);
        this.notificar.mostrar(leerError(e).mensaje);
      },
    });
  }

  protected copiar(token: string) {
    navigator.clipboard.writeText(token).then(
      () => this.notificar.mostrar('Token copiado.'),
      () => this.notificar.mostrar('No se pudo copiar. Selecciónelo manualmente.'),
    );
  }

  protected async revocar(t: TokenApi) {
    const ok = await this.dialogos.pedir({
      titulo: 'Revocar token',
      mensaje: `La herramienta que use "${t.nombre}" dejará de tener acceso.`,
      confirmar: 'Revocar',
    });
    if (!ok) return;
    this.api.revocarToken(t.id).subscribe({
      next: () => this.tokens.recargar(),
      error: (e) => this.notificar.mostrar(leerError(e).mensaje),
    });
  }
}
