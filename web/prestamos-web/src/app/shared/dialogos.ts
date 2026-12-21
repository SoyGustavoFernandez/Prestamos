import { Component, inject, Injectable } from '@angular/core';
import { FormControl, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatDatepicker, MatDatepickerInput, MatDatepickerToggle } from '@angular/material/datepicker';
import { MAT_DIALOG_DATA, MatDialog, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatInputModule } from '@angular/material/input';
import { firstValueFrom } from 'rxjs';

import { aFecha, aIso } from './fechas';
import { mensajeError } from './formularios';

export interface DatosDialogo {
  titulo: string;
  mensaje: string;
  confirmar: string;
  /** Pide un motivo de 3 a 250 caracteres. */
  motivo?: boolean;
  /** Pide una fecha nueva: valor actual y mínimo permitido (`yyyy-MM-dd`). */
  fecha?: { actual: string; minima: string };
}

export interface Respuesta {
  motivo: string;
  fecha: string;
}

@Component({
  selector: 'app-dialogo',
  imports: [ReactiveFormsModule, MatButtonModule, MatDatepicker, MatDatepickerInput, MatDatepickerToggle, MatDialogModule, MatInputModule],
  template: `
    <h2 mat-dialog-title>{{ datos.titulo }}</h2>
    <form [formGroup]="form" (ngSubmit)="aceptar()">
      <mat-dialog-content>
        <p>{{ datos.mensaje }}</p>
        @if (datos.fecha) {
          <mat-form-field class="ancho">
            <mat-label>Nueva fecha</mat-label>
            <input
              matInput
              formControlName="fecha"
              data-testid="dialogo-fecha"
              [matDatepicker]="selector"
              [min]="minima"
            />
            <mat-datepicker-toggle matIconSuffix [for]="selector" />
            <mat-datepicker #selector />
            <mat-error>{{ error(form.controls.fecha) }}</mat-error>
          </mat-form-field>
        }
        @if (datos.motivo) {
          <mat-form-field class="ancho">
            <mat-label>Motivo</mat-label>
            <textarea matInput rows="3" formControlName="motivo" data-testid="dialogo-motivo" maxlength="250"></textarea>
            <mat-error>{{ error(form.controls.motivo) }}</mat-error>
          </mat-form-field>
        }
      </mat-dialog-content>
      <mat-dialog-actions align="end">
        <button mat-button type="button" mat-dialog-close data-testid="dialogo-cancelar">Volver</button>
        <button mat-flat-button type="submit" data-testid="dialogo-confirmar">{{ datos.confirmar }}</button>
      </mat-dialog-actions>
    </form>
  `,
})
export class Dialogo {
  protected readonly datos = inject<DatosDialogo>(MAT_DIALOG_DATA);
  private readonly ref = inject<MatDialogRef<Dialogo, Respuesta>>(MatDialogRef);
  protected readonly error = mensajeError;
  protected readonly minima = this.datos.fecha ? aFecha(this.datos.fecha.minima) : null;
  protected readonly form = new FormGroup({
    motivo: new FormControl('', {
      nonNullable: true,
      validators: this.datos.motivo
        ? [Validators.required, Validators.minLength(3), Validators.maxLength(250)]
        : [],
    }),
    fecha: new FormControl<Date | null>(
      this.datos.fecha ? aFecha(this.datos.fecha.actual) : null,
      this.datos.fecha ? [Validators.required] : [],
    ),
  });

  protected aceptar() {
    this.form.markAllAsTouched();
    if (this.form.invalid) return;
    const { motivo, fecha } = this.form.getRawValue();
    this.ref.close({ motivo: motivo.trim(), fecha: fecha ? aIso(fecha) : '' });
  }
}

@Injectable({ providedIn: 'root' })
export class Dialogos {
  private readonly dialog = inject(MatDialog);

  /** Devuelve `undefined` si el usuario cancela. */
  pedir(datos: DatosDialogo): Promise<Respuesta | undefined> {
    const ref = this.dialog.open<Dialogo, DatosDialogo, Respuesta>(Dialogo, {
      data: datos,
      width: '420px',
      maxWidth: 'calc(100vw - 24px)',
    });
    return firstValueFrom(ref.afterClosed());
  }
}
