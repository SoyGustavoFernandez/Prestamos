import { Component, inject, signal } from '@angular/core';
import { FormControl, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatInputModule } from '@angular/material/input';
import { RouterLink } from '@angular/router';
import { Observable, tap } from 'rxjs';

import { ApiService } from '../../core/api/api.service';
import { leerError } from '../../core/api/errores';
import { PlantillaContrato, VersionPlantilla } from '../../core/api/models';
import { ConfigService } from '../../core/config.service';
import { Dialogos } from '../../shared/dialogos';
import { mensajeError } from '../../shared/formularios';
import { descargar, Notificar } from '../../shared/notificar';
import { FechaHoraPipe } from '../../shared/pipes/fecha.pipe';
import { recurso } from '../../shared/recurso';
import { Aviso, EstadoCarga } from '../../shared/ui';

@Component({
  selector: 'app-config-contrato',
  imports: [ReactiveFormsModule, RouterLink, MatButtonModule, MatInputModule, FechaHoraPipe, Aviso, EstadoCarga],
  template: `
    <div class="pagina">
      <a class="enlace" routerLink="/configuracion">← Configuración</a>
      <h1>Plantilla de contrato</h1>
      <app-estado-carga [cargando]="plantilla.cargando()" [error]="plantilla.error()" (reintentar)="plantilla.recargar()" />
      @if (plantilla.datos(); as p) {
        <p data-testid="contrato-version">Versión {{ p.version }} · {{ p.actualizadaEn | fechaHora }}</p>
        <p>Formato: # títulos, **negrita**, *cursiva*, listas con - o 1., --- para separar. Sin HTML, enlaces ni imágenes.</p>
        <mat-form-field class="ancho">
          <mat-label>Contenido</mat-label>
          <textarea #area matInput rows="18" maxlength="20000" [formControl]="contenido" data-testid="plantilla-contenido"></textarea>
          <mat-error>{{ error(contenido) }}</mat-error>
        </mat-form-field>
        <app-aviso [mensajes]="mensajes()" />
        <div class="acciones">
          <button mat-flat-button type="button" data-testid="plantilla-guardar" [disabled]="ocupado()" (click)="guardar()">Guardar</button>
          <button mat-stroked-button type="button" data-testid="plantilla-vista-previa" [disabled]="ocupado()" (click)="vistaPrevia()">Descargar vista previa</button>
          <button mat-button type="button" data-testid="plantilla-restaurar" [disabled]="ocupado()" (click)="restaurar()">Restaurar texto original</button>
        </div>
        <section class="tarjeta">
          <h2>Marcadores (toque para insertar)</h2>
          <ul class="marcadores">
            @for (m of p.marcadores; track m.marcador) {
              <li>
                <button mat-stroked-button type="button" (click)="insertar(area, m.marcador)">{{ m.marcador }}</button>
                <span>{{ m.descripcion }}</span>
              </li>
            }
          </ul>
        </section>
        <section class="tarjeta">
          <h2>Versiones</h2>
          <ul data-testid="plantilla-versiones">
            @for (v of versiones(); track v.version) {
              <li>Versión {{ v.version }} · {{ v.creadaEn | fechaHora }} @if (v.activa) { (activa) }</li>
            }
          </ul>
        </section>
      }
    </div>
  `,
  styles: `
    .marcadores {
      display: grid;
      grid-template-columns: repeat(auto-fill, minmax(min(240px, 100%), 1fr));
      gap: 12px;
      margin: 0;
      padding: 0;
      list-style: none;

      li {
        display: flex;
        flex-direction: column;
        align-items: flex-start;
        min-width: 0;
      }

      button {
        max-width: 100%;
        height: auto;
        overflow-wrap: anywhere;
      }
    }
  `,
})
export class ConfigContrato {
  private readonly api = inject(ApiService);
  private readonly notificar = inject(Notificar);
  private readonly dialogos = inject(Dialogos);
  protected readonly error = mensajeError;
  protected readonly ocupado = signal(false);
  protected readonly mensajes = signal<string[]>([]);
  protected readonly versiones = signal<VersionPlantilla[]>([]);
  protected readonly contenido = new FormControl('', {
    nonNullable: true,
    validators: [Validators.required, Validators.maxLength(20000)],
  });
  protected readonly plantilla = recurso(() =>
    this.api.plantillaContrato().pipe(tap((p) => this.contenido.setValue(p.contenido))),
  );

  constructor() {
    inject(ConfigService).obtener().subscribe({ error: () => undefined });
    this.plantilla.recargar();
    this.cargarVersiones();
  }

  private cargarVersiones() {
    this.api.versionesPlantillaContrato().subscribe({
      next: (v) => this.versiones.set(v),
      error: (e) => this.notificar.mostrar(leerError(e).mensaje),
    });
  }

  protected insertar(area: HTMLTextAreaElement, marcador: string) {
    const { selectionStart: desde, selectionEnd: hasta, value } = area;
    this.contenido.setValue(value.slice(0, desde) + marcador + value.slice(hasta));
    area.focus();
    area.setSelectionRange(desde + marcador.length, desde + marcador.length);
  }

  protected guardar() {
    this.contenido.markAsTouched();
    if (this.contenido.invalid) return;
    this.aplicar(this.api.guardarPlantillaContrato(this.contenido.value), 'Plantilla guardada.');
  }

  protected async restaurar() {
    const ok = await this.dialogos.pedir({
      titulo: 'Restaurar plantilla',
      mensaje: 'Se creará una versión nueva con el texto original.',
      confirmar: 'Restaurar',
    });
    if (ok) this.aplicar(this.api.restaurarPlantillaContrato(), 'Plantilla restaurada.');
  }

  protected vistaPrevia() {
    this.ocupado.set(true);
    this.mensajes.set([]);
    this.api.vistaPreviaPlantillaContrato(this.contenido.value).subscribe({
      next: (pdf) => {
        this.ocupado.set(false);
        descargar(pdf, 'vista-previa-contrato.pdf');
      },
      error: async (e) => {
        // Con `responseType: blob` el ProblemDetails llega como archivo.
        this.ocupado.set(false);
        let mensaje = leerError(e).mensaje;
        try {
          const cuerpo = JSON.parse(await (e.error as Blob).text());
          mensaje = cuerpo.errors?.contenido?.join(' ') ?? cuerpo.detail ?? mensaje;
        } catch {
          // Sin cuerpo legible: se conserva el mensaje genérico.
        }
        this.mensajes.set([mensaje]);
      },
    });
  }

  private aplicar(peticion: Observable<PlantillaContrato>, exito: string) {
    this.ocupado.set(true);
    this.mensajes.set([]);
    peticion.subscribe({
      next: (p) => {
        this.ocupado.set(false);
        this.plantilla.datos.set(p);
        this.contenido.setValue(p.contenido);
        this.cargarVersiones();
        this.notificar.mostrar(exito);
      },
      error: (e) => {
        this.ocupado.set(false);
        const error = leerError(e);
        this.mensajes.set([error.errores['contenido']?.join(' ') ?? error.mensaje]);
      },
    });
  }
}
