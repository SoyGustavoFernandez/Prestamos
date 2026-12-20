import { Component, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormControl, FormGroup, ReactiveFormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';
import { RouterLink } from '@angular/router';
import { debounceTime } from 'rxjs';

import { ApiService } from '../../core/api/api.service';
import { EstadoPrestamo, Modalidad } from '../../core/api/models';
import { recurso } from '../../shared/recurso';
import { EstadoCarga, Paginador } from '../../shared/ui';
import { PrestamosTabla } from './resumen-tabla';

@Component({
  selector: 'app-prestamos-lista',
  imports: [ReactiveFormsModule, RouterLink, MatButtonModule, MatIconModule, MatInputModule, MatSelectModule, EstadoCarga, Paginador, PrestamosTabla],
  template: `
    <div class="pagina">
      <div class="cabecera">
        <h1>Préstamos</h1>
        <a mat-flat-button routerLink="/prestamos/nuevo" data-testid="prestamo-nuevo">
          <mat-icon aria-hidden="true">add</mat-icon> Nuevo préstamo
        </a>
      </div>
      <form class="formulario" [formGroup]="filtro">
        <mat-form-field>
          <mat-label>Código (P-000123)</mat-label>
          <input matInput formControlName="codigo" data-testid="prestamos-codigo" autocomplete="off" />
        </mat-form-field>
        <mat-form-field>
          <mat-label>Estado</mat-label>
          <mat-select formControlName="estado" multiple data-testid="prestamos-estado">
            @for (e of estados; track e) { <mat-option [value]="e">{{ e }}</mat-option> }
          </mat-select>
        </mat-form-field>
        <mat-form-field>
          <mat-label>Modalidad</mat-label>
          <mat-select formControlName="modalidad" data-testid="prestamos-modalidad">
            <mat-option [value]="null">Todas</mat-option>
            <mat-option value="Diario">Diario</mat-option>
            <mat-option value="Semanal">Semanal</mat-option>
            <mat-option value="Mensual">Mensual</mat-option>
            <mat-option value="FechaLibre">Fecha libre</mat-option>
          </mat-select>
        </mat-form-field>
        <mat-form-field>
          <mat-label>Atraso</mat-label>
          <mat-select formControlName="atrasado" data-testid="prestamos-atrasado">
            <mat-option [value]="null">Todos</mat-option>
            <mat-option [value]="true">Atrasados</mat-option>
            <mat-option [value]="false">Al día</mat-option>
          </mat-select>
        </mat-form-field>
      </form>
      <app-estado-carga [cargando]="lista.cargando()" [error]="lista.error()" (reintentar)="lista.recargar()" />
      @if (lista.datos(); as r) {
        @if (r.items.length) {
          <app-prestamos-tabla [prestamos]="r.items" />
          <app-paginador [page]="r.page" [pageSize]="r.pageSize" [total]="r.total" (cambiar)="buscar($event)" />
        } @else {
          <p class="vacio" data-testid="estado-vacio">No hay préstamos con esos filtros.</p>
        }
      }
    </div>
  `,
})
export class PrestamosLista {
  private readonly api = inject(ApiService);
  private readonly page = signal(1);
  protected readonly estados: EstadoPrestamo[] = ['Activo', 'Prorrogado', 'Cancelado', 'Renovado', 'Anulado'];
  protected readonly filtro = new FormGroup({
    codigo: new FormControl('', { nonNullable: true }),
    estado: new FormControl<EstadoPrestamo[]>([], { nonNullable: true }),
    modalidad: new FormControl<Modalidad | null>(null),
    atrasado: new FormControl<boolean | null>(null),
  });
  protected readonly lista = recurso(() => {
    const f = this.filtro.getRawValue();
    return this.api.prestamos({ ...f, codigo: f.codigo.trim(), page: this.page(), pageSize: 20 });
  });

  constructor() {
    this.filtro.valueChanges
      .pipe(debounceTime(300), takeUntilDestroyed())
      .subscribe(() => this.buscar(1));
    this.buscar(1);
  }

  protected buscar(page: number) {
    this.page.set(page);
    this.lista.recargar();
  }
}
