import { Component, inject, signal } from '@angular/core';
import {
  FormArray,
  FormControl,
  FormGroup,
  ReactiveFormsModule,
  ValidatorFn,
  Validators,
} from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';
import { RouterLink } from '@angular/router';
import { tap } from 'rxjs';

import { ApiService } from '../../core/api/api.service';
import { leerError } from '../../core/api/errores';
import { Configuracion } from '../../core/api/models';
import { AuthService } from '../../core/auth/auth.service';
import { ConfigService } from '../../core/config.service';
import { aplicarErrores, mensajeError } from '../../shared/formularios';
import { Notificar } from '../../shared/notificar';
import { aPorcentaje, desdePorcentaje } from '../../shared/numeros';
import { recurso } from '../../shared/recurso';
import { Aviso, EstadoCarga } from '../../shared/ui';
import { dniValido } from '../clientes/formulario';

const texto = (max: number, ...v: ValidatorFn[]) =>
  new FormControl('', { nonNullable: true, validators: [Validators.maxLength(max), ...v] });

const entero = (min: number, max: number) =>
  new FormControl(min, {
    nonNullable: true,
    validators: [Validators.required, Validators.min(min), Validators.max(max)],
  });

const tasa = (valor: number | null) =>
  new FormControl<number | null>(valor, [
    Validators.required,
    Validators.min(0.0001),
    Validators.max(1000),
  ]);

import { MiPlanResumen } from './mi-plan';
import { MisDatos } from './mis-datos';

import { Cobradores } from './cobradores';
import { ResumenCorreo } from './resumen-correo';

@Component({
  selector: 'app-config-general',
  imports: [ResumenCorreo, Cobradores, MiPlanResumen, MisDatos, ReactiveFormsModule, RouterLink, MatButtonModule, MatIconModule, MatInputModule, MatSelectModule, Aviso, EstadoCarga],
  templateUrl: './general.html',
  styles: `
    .tasa {
      display: flex;
      align-items: flex-start;
      gap: 8px;

      mat-form-field {
        flex: 1;
        min-width: 0;
      }

      button {
        margin-top: 4px;
      }
    }
  `,
})
export class ConfigGeneral {
  private readonly api = inject(ApiService);
  private readonly config = inject(ConfigService);
  private readonly notificar = inject(Notificar);
  protected readonly auth = inject(AuthService);
  protected readonly error = mensajeError;
  /** Oculto por ahora; pendiente de decidir (docs/decisiones.md). */
  protected readonly verTokensApi = signal(false);
  protected readonly guardando = signal(false);
  protected readonly mensajes = signal<string[]>([]);
  protected readonly pasos = [0.01, 0.1, 0.5, 1];
  protected readonly zonas = signal<string[]>(Intl.supportedValuesOf('timeZone'));
  protected readonly form = new FormGroup({
    nombreNegocio: texto(150, Validators.required, Validators.minLength(2)),
    tasasDisponibles: new FormArray<FormControl<number | null>>([]),
    pasoRedondeo: new FormControl(0.01, { nonNullable: true }),
    zonaHoraria: new FormControl('America/Lima', { nonNullable: true }),
    periodoProrrogaFechaLibreMeses: entero(1, 12),
    diasAvisoPrevio: entero(0, 30),
    prestamistaNombre: texto(150),
    prestamistaDni: texto(8, dniValido),
    prestamistaDireccion: texto(250),
  });
  protected readonly datos = recurso(() => this.api.configuracion().pipe(tap((c) => this.rellenar(c))));

  constructor() {
    this.datos.recargar();
  }

  private rellenar(c: Configuracion) {
    if (!this.zonas().includes(c.zonaHoraria)) this.zonas.update((z) => [c.zonaHoraria, ...z]);
    this.form.controls.tasasDisponibles.clear();
    for (const t of c.tasasDisponibles) this.form.controls.tasasDisponibles.push(tasa(aPorcentaje(t)));
    this.form.patchValue({
      nombreNegocio: c.nombreNegocio,
      pasoRedondeo: c.pasoRedondeo,
      zonaHoraria: c.zonaHoraria,
      periodoProrrogaFechaLibreMeses: c.periodoProrrogaFechaLibreMeses,
      diasAvisoPrevio: c.diasAvisoPrevio,
      prestamistaNombre: c.prestamistaNombre ?? '',
      prestamistaDni: c.prestamistaDni ?? '',
      prestamistaDireccion: c.prestamistaDireccion ?? '',
    });
  }

  protected agregarTasa() {
    this.form.controls.tasasDisponibles.push(tasa(null));
  }

  protected quitarTasa(i: number) {
    this.form.controls.tasasDisponibles.removeAt(i);
  }

  protected guardar() {
    this.form.markAllAsTouched();
    if (this.form.invalid || this.guardando()) return;
    const v = this.form.getRawValue();
    const tasas = v.tasasDisponibles.map((t) => desdePorcentaje(Number(t)));
    if (!tasas.length || new Set(tasas).size !== tasas.length) {
      this.mensajes.set(['Registre al menos una tasa y sin valores repetidos.']);
      return;
    }
    this.guardando.set(true);
    this.mensajes.set([]);
    this.api
      .guardarConfiguracion({
        ...v,
        nombreNegocio: v.nombreNegocio.trim(),
        tasasDisponibles: tasas,
        periodoProrrogaFechaLibreMeses: Number(v.periodoProrrogaFechaLibreMeses),
        diasAvisoPrevio: Number(v.diasAvisoPrevio),
        prestamistaNombre: v.prestamistaNombre.trim() || null,
        prestamistaDni: v.prestamistaDni.trim() || null,
        prestamistaDireccion: v.prestamistaDireccion.trim() || null,
      })
      .subscribe({
        next: (c) => {
          this.guardando.set(false);
          this.config.invalidar();
          this.config.obtener().subscribe({ error: () => undefined });
          this.rellenar(c);
          this.notificar.mostrar('Configuración guardada.');
        },
        error: (e) => {
          this.guardando.set(false);
          this.mensajes.set(aplicarErrores(this.form, leerError(e)));
        },
      });
  }
}
