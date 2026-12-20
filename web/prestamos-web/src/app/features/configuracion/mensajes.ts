import { Component, inject, signal } from '@angular/core';
import { FormControl, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatInputModule } from '@angular/material/input';
import { RouterLink } from '@angular/router';
import { map, Observable } from 'rxjs';

import { ApiService } from '../../core/api/api.service';
import { leerError } from '../../core/api/errores';
import { PlantillaMensaje, TipoMensaje } from '../../core/api/models';
import { mensajeError } from '../../shared/formularios';
import { Notificar } from '../../shared/notificar';
import { recurso } from '../../shared/recurso';
import { EstadoCarga } from '../../shared/ui';

const TITULOS: Record<TipoMensaje, string> = {
  ProximoAVencer: 'Próximo a vencer',
  VenceHoy: 'Vence hoy',
  Vencido: 'Vencido',
};

interface Fila {
  tipo: TipoMensaje;
  titulo: string;
  control: FormControl<string>;
}

@Component({
  selector: 'app-config-mensajes',
  imports: [ReactiveFormsModule, RouterLink, MatButtonModule, MatInputModule, EstadoCarga],
  template: `
    <div class="pagina estrecha">
      <a class="enlace" routerLink="/configuracion">← Configuración</a>
      <h1>Plantillas de mensajes</h1>
      <p>Marcadores disponibles: {{ marcadores }}</p>
      <app-estado-carga [cargando]="filas.cargando()" [error]="filas.error()" (reintentar)="filas.recargar()" />
      @for (f of filas.datos(); track f.tipo) {
        <section class="tarjeta">
          <h2>{{ f.titulo }}</h2>
          <mat-form-field class="ancho">
            <mat-label>Mensaje: {{ f.titulo }}</mat-label>
            <textarea matInput rows="5" maxlength="1000" [formControl]="f.control" [attr.data-testid]="'mensaje-' + f.tipo"></textarea>
            <mat-error>{{ error(f.control) }}</mat-error>
          </mat-form-field>
          <div class="acciones">
            <button mat-flat-button type="button" [attr.data-testid]="'mensaje-guardar-' + f.tipo" [disabled]="ocupado()" (click)="guardar(f)">Guardar</button>
            <button mat-button type="button" [attr.data-testid]="'mensaje-restaurar-' + f.tipo" [disabled]="ocupado()" (click)="restaurar(f)">Restaurar texto original</button>
          </div>
        </section>
      }
    </div>
  `,
})
export class ConfigMensajes {
  private readonly api = inject(ApiService);
  private readonly notificar = inject(Notificar);
  protected readonly error = mensajeError;
  protected readonly ocupado = signal(false);
  protected readonly marcadores = [
    'Cliente.Nombre',
    'Cuota.Monto',
    'Cuota.Saldo',
    'Cuota.Fecha',
    'Cuota.Numero',
    'Prestamo.NumeroCuotas',
    'Prestamo.SaldoTotal',
    'DiasAtraso',
  ]
    .map((m) => `{{${m}}}`)
    .join(' ');
  protected readonly filas = recurso(() =>
    this.api.plantillasMensaje().pipe(
      map((lista) =>
        lista.map(
          (p): Fila => ({
            tipo: p.tipo,
            titulo: TITULOS[p.tipo],
            control: new FormControl(p.contenido, {
              nonNullable: true,
              validators: [Validators.required, Validators.maxLength(1000)],
            }),
          }),
        ),
      ),
    ),
  );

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
