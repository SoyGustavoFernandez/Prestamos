import { Component, inject, signal } from '@angular/core';
import { FormControl, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatButtonToggleModule } from '@angular/material/button-toggle';
import { RouterLink } from '@angular/router';
import { Observable, tap } from 'rxjs';

import { ApiService } from '../../core/api/api.service';
import { leerError } from '../../core/api/errores';
import { Configuracion, PlantillaContrato, VersionPlantilla } from '../../core/api/models';
import { ConfigService } from '../../core/config.service';
import { Dialogos } from '../../shared/dialogos';
import { datosContrato, GrupoDatos } from '../../shared/editor/datos';
import { EditorPlantilla } from '../../shared/editor/editor-plantilla';
import { descargar, Notificar } from '../../shared/notificar';
import { FechaHoraPipe } from '../../shared/pipes/fecha.pipe';
import { recurso } from '../../shared/recurso';
import { Aviso, EstadoCarga } from '../../shared/ui';

@Component({
  selector: 'app-config-contrato',
  imports: [ReactiveFormsModule, RouterLink, MatButtonModule, MatButtonToggleModule, FechaHoraPipe, Aviso, EditorPlantilla, EstadoCarga],
  template: `
    <div class="pagina">
      <a class="enlace" routerLink="/configuracion">← Configuración</a>
      <h1>Plantilla de contrato</h1>
      <app-estado-carga [cargando]="plantilla.cargando()" [error]="plantilla.error()" (reintentar)="plantilla.recargar()" />
      @if (grupos() && plantilla.datos(); as p) {
        <p data-testid="contrato-version">Versión {{ p.version }} · {{ p.actualizadaEn | fechaHora }}</p>
        <p>
          Escriba como en una hoja. Lo que está en verde se llena solo con los datos de cada préstamo: para agregar uno, toque
          donde debe ir y luego «Insertar dato».
        </p>
        <mat-button-toggle-group class="vista" aria-label="Vista del contrato" hideSingleSelectionIndicator [value]="ejemplo()" (change)="ejemplo.set($event.value)">
          <mat-button-toggle [value]="false" data-testid="plantilla-editar">Editar</mat-button-toggle>
          <mat-button-toggle [value]="true" data-testid="plantilla-ejemplo">Ver con un ejemplo</mat-button-toggle>
        </mat-button-toggle-group>
        <app-editor-plantilla
          modo="contrato"
          etiqueta="Contrato"
          testid="plantilla-contenido"
          [grupos]="grupos()!"
          [ejemplo]="ejemplo()"
          [formControl]="contenido"
        />
        @if (contenido.touched && contenido.invalid) {
          <app-aviso [mensajes]="[contenido.hasError('required') ? 'Escriba el contrato.' : 'El contrato es demasiado largo.']" />
        }
        <app-aviso [mensajes]="mensajes()" />
        <div class="acciones">
          <button mat-flat-button type="button" data-testid="plantilla-guardar" [disabled]="ocupado()" (click)="guardar()">Guardar</button>
          <button mat-stroked-button type="button" data-testid="plantilla-vista-previa" [disabled]="ocupado()" (click)="vistaPrevia()">Descargar ejemplo en PDF</button>
          <button mat-button type="button" data-testid="plantilla-restaurar" [disabled]="ocupado()" (click)="restaurar()">Restaurar texto original</button>
        </div>
        <section class="tarjeta">
          <h2>Cambios anteriores</h2>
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
    .vista {
      --mat-button-toggle-height: 44px;
      align-self: flex-start;
    }
  `,
})
export class ConfigContrato {
  private readonly api = inject(ApiService);
  private readonly notificar = inject(Notificar);
  private readonly dialogos = inject(Dialogos);
  protected readonly ocupado = signal(false);
  protected readonly mensajes = signal<string[]>([]);
  protected readonly ejemplo = signal(false);
  protected readonly grupos = signal<GrupoDatos[] | null>(null);
  protected readonly versiones = signal<VersionPlantilla[]>([]);
  protected readonly contenido = new FormControl('', {
    nonNullable: true,
    validators: [Validators.required, Validators.maxLength(20000)],
  });
  protected readonly plantilla = recurso(() =>
    this.api.plantillaContrato().pipe(tap((p) => this.contenido.setValue(p.contenido))),
  );

  constructor() {
    const config = inject(ConfigService);
    const armar = (c?: Configuracion) =>
      this.grupos.set(datosContrato(config.hoy(), { nombre: c?.prestamistaNombre ?? null, dni: c?.prestamistaDni ?? null }));
    config.obtener().subscribe({ next: armar, error: () => armar() });
    this.plantilla.recargar();
    this.cargarVersiones();
  }

  private cargarVersiones() {
    this.api.versionesPlantillaContrato().subscribe({
      next: (v) => this.versiones.set(v),
      error: (e) => this.notificar.mostrar(leerError(e).mensaje),
    });
  }

  protected guardar() {
    this.contenido.markAsTouched();
    if (this.contenido.invalid) return;
    this.aplicar(this.api.guardarPlantillaContrato(this.contenido.value), 'Contrato guardado.');
  }

  protected async restaurar() {
    const ok = await this.dialogos.pedir({
      titulo: 'Restaurar texto original',
      mensaje: 'El contrato volverá al texto original y se perderán sus cambios.',
      confirmar: 'Restaurar',
    });
    if (ok) this.aplicar(this.api.restaurarPlantillaContrato(), 'Texto original restaurado.');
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
