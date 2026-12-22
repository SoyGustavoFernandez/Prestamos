import { Component, computed, inject, input } from '@angular/core';
import { ReactiveFormsModule } from '@angular/forms';
import { MatDatepicker, MatDatepickerInput, MatDatepickerToggle } from '@angular/material/datepicker';
import { MatInputModule } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';

import { ConfigService } from '../../core/config.service';
import { aFecha } from '../../shared/fechas';
import { mensajeError } from '../../shared/formularios';
import { aPorcentaje } from '../../shared/numeros';
import { FormCondiciones } from './condiciones';

@Component({
  selector: 'app-condiciones-campos',
  imports: [ReactiveFormsModule, MatDatepicker, MatDatepickerInput, MatDatepickerToggle, MatInputModule, MatSelectModule],
  template: `
    <div class="formulario" [formGroup]="form()">
      <mat-form-field>
        <mat-label>Capital (S/)</mat-label>
        <input matInput inputmode="decimal" formControlName="capital" data-testid="prestamo-capital" required />
        <mat-error>{{ error(c().capital) }}</mat-error>
      </mat-form-field>
      <mat-form-field>
        <mat-label>Interés</mat-label>
        <mat-select formControlName="tipoInteres" data-testid="prestamo-tipo-interes">
          <mat-option value="Tasa">Tasa</mat-option>
          <mat-option value="SinInteres">Sin interés</mat-option>
          <mat-option value="Manual">Total manual</mat-option>
        </mat-select>
      </mat-form-field>
      @if (c().tipoInteres.value === 'Tasa') {
        <mat-form-field>
          <mat-label>{{ alFinal() ? 'Tasa por mes' : 'Tasa' }}</mat-label>
          <mat-select formControlName="tasaInteres" data-testid="prestamo-tasa" required>
            @for (t of tasas(); track t) { <mat-option [value]="t">{{ porcentaje(t) }} %</mat-option> }
          </mat-select>
          <mat-error>{{ error(c().tasaInteres) }}</mat-error>
        </mat-form-field>
      }
      @if (c().tipoInteres.value === 'Manual') {
        <mat-form-field>
          <mat-label>Total a devolver (S/)</mat-label>
          <input matInput inputmode="decimal" formControlName="totalManual" data-testid="prestamo-total-manual" required />
          <mat-error>{{ error(c().totalManual) }}</mat-error>
        </mat-form-field>
        <mat-form-field>
          <mat-label>Monto de cuota (opcional)</mat-label>
          <input matInput inputmode="decimal" formControlName="montoCuotaManual" data-testid="prestamo-cuota-manual" />
          <mat-error>{{ error(c().montoCuotaManual) }}</mat-error>
        </mat-form-field>
      }
      <mat-form-field>
        <mat-label>Modalidad</mat-label>
        <mat-select formControlName="modalidad" data-testid="prestamo-modalidad">
          <mat-option value="Diario">Diario</mat-option>
          <mat-option value="Semanal">Semanal</mat-option>
          <mat-option value="Mensual">Mensual</mat-option>
          <mat-option value="FechaLibre">Fecha libre</mat-option>
        </mat-select>
      </mat-form-field>
      @if (c().modalidad.value !== 'FechaLibre') {
        <mat-form-field>
          <mat-label>Número de cuotas</mat-label>
          <input matInput type="number" inputmode="numeric" min="1" max="730" formControlName="numeroCuotas" data-testid="prestamo-cuotas" required />
          <mat-error>{{ error(c().numeroCuotas) }}</mat-error>
        </mat-form-field>
      }
      @if (c().modalidad.value === 'Mensual') {
        <mat-form-field>
          <mat-label>Se paga</mat-label>
          <mat-select formControlName="reglaMensual" data-testid="prestamo-regla-mensual">
            <mat-option value="DiaFijo">Un día fijo del mes</mat-option>
            <mat-option value="FinDeMes">A fin de mes</mat-option>
          </mat-select>
        </mat-form-field>
        @if (c().reglaMensual.value === 'DiaFijo') {
          <mat-form-field>
            <mat-label>Día de pago (1 a 31)</mat-label>
            <input matInput type="number" inputmode="numeric" min="1" max="31" formControlName="diaPagoMensual" data-testid="prestamo-dia-pago" required />
            <mat-error>{{ error(c().diaPagoMensual) }}</mat-error>
          </mat-form-field>
        }
      }
      @if (c().formaPagoCapital.enabled) {
        <mat-form-field class="completo">
          <mat-label>¿Cómo paga el capital?</mat-label>
          <mat-select formControlName="formaPagoCapital" data-testid="prestamo-forma-capital">
            <mat-option value="Repartido">Un poco en cada cuota</mat-option>
            <mat-option value="AlFinal">Todo al final (cada mes solo interés)</mat-option>
          </mat-select>
          <mat-error>{{ error(c().formaPagoCapital) }}</mat-error>
        </mat-form-field>
        @if (alFinal()) {
          <p class="completo" data-testid="prestamo-forma-capital-ayuda">
            Cada mes paga solo el interés. En la última cuota paga el interés y todo el capital.
          </p>
        }
      }
      <mat-form-field>
        <mat-label>Fecha de entrega</mat-label>
        <input matInput formControlName="fechaEntrega" data-testid="prestamo-fecha-entrega" [matDatepicker]="entrega" [max]="hoy" placeholder="dd/mm/aaaa" />
        <mat-datepicker-toggle matIconSuffix [for]="entrega" />
        <mat-datepicker #entrega />
        <mat-error>{{ error(c().fechaEntrega) }}</mat-error>
      </mat-form-field>
      <mat-form-field>
        <mat-label>{{ c().modalidad.value === 'FechaLibre' ? 'Fecha de pago acordada' : 'Fecha de la primera cuota' }}</mat-label>
        <input matInput formControlName="fechaPrimeraCuota" data-testid="prestamo-fecha-primera" [matDatepicker]="primera" [min]="c().fechaEntrega.value" placeholder="dd/mm/aaaa" />
        <mat-datepicker-toggle matIconSuffix [for]="primera" />
        <mat-datepicker #primera />
        <mat-error>{{ error(c().fechaPrimeraCuota) }}</mat-error>
      </mat-form-field>
      <mat-form-field class="completo">
        <mat-label>Notas (opcional)</mat-label>
        <textarea matInput rows="2" formControlName="notas" data-testid="prestamo-notas"></textarea>
        <mat-error>{{ error(c().notas) }}</mat-error>
      </mat-form-field>
    </div>
  `,
})
export class CondicionesCampos {
  readonly form = input.required<FormCondiciones>();
  readonly tasas = input<number[]>([]);
  protected readonly c = computed(() => this.form().controls);
  protected readonly error = mensajeError;
  protected readonly porcentaje = aPorcentaje;

  protected alFinal() {
    const control = this.c().formaPagoCapital;
    return control.enabled && control.value === 'AlFinal';
  }
  protected readonly hoy = aFecha(inject(ConfigService).hoy());
}
