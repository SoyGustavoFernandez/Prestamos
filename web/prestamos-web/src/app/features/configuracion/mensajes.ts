import { Component, inject, signal } from '@angular/core';
import { FormControl, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { RouterLink } from '@angular/router';
import { map, Observable } from 'rxjs';

import { ConfigService } from '../../core/config.service';
import { ApiService } from '../../core/api/api.service';
import { leerError } from '../../core/api/errores';
import { PlantillaMensaje, TipoMensaje } from '../../core/api/models';
import { datosMensaje, GrupoDatos } from '../../shared/editor/datos';
import { EditorPlantilla } from '../../shared/editor/editor-plantilla';
import { ejemploMensaje } from '../../shared/editor/formato';
import { mensajeError } from '../../shared/formularios';
import { Notificar } from '../../shared/notificar';
import { recurso } from '../../shared/recurso';
import { EstadoCarga } from '../../shared/ui';

const TITULOS: Record<TipoMensaje, string> = {
  ProximoAVencer: 'Próximo a vencer',
  VenceHoy: 'Vence hoy',
  Vencido: 'Vencido',
};

/** Días entre el vencimiento de la cuota de ejemplo y hoy. */
const DIAS: Record<TipoMensaje, number> = { ProximoAVencer: 1, VenceHoy: 0, Vencido: -3 };

interface Fila {
  tipo: TipoMensaje;
  titulo: string;
  control: FormControl<string>;
  grupos: GrupoDatos[];
  ejemplos: ReadonlyMap<string, string>;
}

@Component({
  selector: 'app-config-mensajes',
  imports: [ReactiveFormsModule, RouterLink, MatButtonModule, EditorPlantilla, EstadoCarga],
  template: `
    <div class="pagina estrecha">
      <a class="enlace" routerLink="/configuracion">← Configuración</a>
      <h1>Mensajes de WhatsApp</h1>
      <p>
        Escriba el mensaje como lo enviaría por WhatsApp. Lo que está en verde se llena solo con los datos de cada cliente: para
        agregar uno, toque donde debe ir y luego «Insertar dato».
      </p>
      <app-estado-carga [cargando]="filas.cargando()" [error]="filas.error()" (reintentar)="filas.recargar()" />
      @for (f of filas.datos(); track f.tipo) {
        <section class="tarjeta">
          <h2>{{ f.titulo }}</h2>
          <app-editor-plantilla modo="mensaje" [etiqueta]="'Mensaje: ' + f.titulo" [testid]="'mensaje-' + f.tipo" [grupos]="f.grupos" [formControl]="f.control" />
          @if (f.control.touched && f.control.invalid) {
            <p class="error" role="alert">{{ error(f.control) }}</p>
          }
          <h3>Así lo recibirá su cliente</h3>
          <p class="burbuja" [attr.data-testid]="'mensaje-ejemplo-' + f.tipo">@for (t of ejemplo(f); track $index) {@if (t.negrita) {<strong>{{ t.texto }}</strong>} @else {{{ t.texto }}}}</p>
          <div class="acciones">
            <button mat-flat-button type="button" [attr.data-testid]="'mensaje-guardar-' + f.tipo" [disabled]="ocupado()" (click)="guardar(f)">Guardar</button>
            <button mat-button type="button" [attr.data-testid]="'mensaje-restaurar-' + f.tipo" [disabled]="ocupado()" (click)="restaurar(f)">Restaurar texto original</button>
          </div>
        </section>
      }
    </div>
  `,
  styles: `
    h3 {
      margin: 16px 0 8px;
      font: var(--mat-sys-label-large);
    }

    .burbuja {
      width: fit-content;
      max-width: 100%;
      margin: 0 0 16px;
      padding: 10px 14px;
      border-radius: 4px 14px 14px;
      background: var(--mat-sys-secondary-container);
      white-space: pre-wrap;
      overflow-wrap: anywhere;
    }

    .error {
      margin: 8px 0 0;
      color: var(--estado-vencido);
    }
  `,
})
export class ConfigMensajes {
  private readonly api = inject(ApiService);
  private readonly config = inject(ConfigService);
  private readonly notificar = inject(Notificar);
  protected readonly error = mensajeError;
  protected readonly ocupado = signal(false);
  protected readonly filas = recurso(() =>
    this.api.plantillasMensaje().pipe(
      map((lista) =>
        lista.map((p): Fila => {
          const grupos = datosMensaje(this.config.hoy(), DIAS[p.tipo]);
          return {
            tipo: p.tipo,
            titulo: TITULOS[p.tipo],
            grupos,
            ejemplos: new Map(grupos.flatMap((g) => g.datos.map((d) => [d.clave, d.ejemplo]))),
            control: new FormControl(p.contenido, {
              nonNullable: true,
              validators: [Validators.required, Validators.maxLength(1000)],
            }),
          };
        }),
      ),
    ),
  );

  protected ejemplo(f: Fila) {
    return ejemploMensaje(f.control.value, f.ejemplos);
  }

  constructor() {
    this.filas.recargar();
  }

  protected guardar(f: Fila) {
    f.control.markAsTouched();
    if (f.control.invalid) return;
    this.enviar(f, this.api.guardarPlantillaMensaje(f.tipo, f.control.value), 'Mensaje guardado.');
  }

  protected restaurar(f: Fila) {
    this.enviar(f, this.api.restaurarPlantillaMensaje(f.tipo), 'Texto original restaurado.');
  }

  private enviar(f: Fila, peticion: Observable<PlantillaMensaje>, exito: string) {
    this.ocupado.set(true);
    peticion.subscribe({
      next: (p) => {
        this.ocupado.set(false);
        f.control.setValue(p.contenido);
        this.notificar.mostrar(exito);
      },
      error: (e) => {
        this.ocupado.set(false);
        const error = leerError(e);
        const campo = error.errores['contenido']?.join(' ');
        if (campo) {
          f.control.setErrors({ servidor: campo });
          f.control.markAsTouched();
        }
        this.notificar.mostrar(campo ?? error.mensaje);
      },
    });
  }
}
