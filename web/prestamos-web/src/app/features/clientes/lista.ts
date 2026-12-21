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
import { MonedaPipe } from '../../shared/pipes/moneda.pipe';
import { recurso } from '../../shared/recurso';
import { Estado, EstadoCarga, Paginador } from '../../shared/ui';

@Component({
  selector: 'app-clientes-lista',
  imports: [ReactiveFormsModule, RouterLink, MatButtonModule, MatIconModule, MatInputModule, MatSelectModule, MonedaPipe, Estado, EstadoCarga, Paginador],
  template: `
    <div class="pagina">
      <div class="cabecera">
        <h1>Clientes</h1>
        <a mat-flat-button routerLink="/clientes/nuevo" data-testid="cliente-nuevo">
          <mat-icon aria-hidden="true">person_add</mat-icon> Nuevo cliente
        </a>
      </div>
      <form class="formulario" [formGroup]="filtro" (ngSubmit)="buscar(1)">
        <mat-form-field>
          <mat-label>Buscar por nombre, DNI o teléfono</mat-label>
          <input matInput type="search" formControlName="texto" data-testid="clientes-buscar" autocomplete="off" />
        </mat-form-field>
        <mat-form-field>
          <mat-label>Mostrar</mat-label>
          <mat-select formControlName="activo" data-testid="clientes-filtro-activo">
            <mat-option value="activos">Activos</mat-option>
            <mat-option value="inactivos">Inactivos</mat-option>
            <mat-option value="todos">Todos</mat-option>
          </mat-select>
        </mat-form-field>
      </form>
      <app-estado-carga [cargando]="lista.cargando()" [error]="lista.error()" (reintentar)="lista.recargar()" />
      @if (lista.datos(); as r) {
        @if (r.items.length) {
          <table class="tabla compacta">
            <thead>
              <tr><th>Cliente</th><th>DNI</th><th>Teléfono</th><th>Préstamos vigentes</th><th>Saldo</th><th>Situación</th></tr>
            </thead>
            <tbody>
              @for (c of r.items; track c.id) {
                <tr data-testid="cliente-fila">
                  <td data-label="Cliente" class="principal"><a class="enlace" [routerLink]="['/clientes', c.id]" data-testid="cliente-enlace">{{ c.nombreCompleto }}</a></td>
                  <td data-label="DNI">{{ c.dni ?? '—' }}</td>
                  <td data-label="Teléfono">{{ c.telefono }}</td>
                  <td data-label="Préstamos vigentes">{{ c.prestamosVigentes }}</td>
                  <td data-label="Saldo" class="num">{{ c.saldoPendiente | moneda }}</td>
                  <td data-label="Situación">
                    @if (!c.activo) { <app-estado valor="Inactivo" /> }
                    @else if (c.estaAtrasado) { <app-estado valor="Vencido" texto="Atrasado" /> }
                    @else { <app-estado valor="Pagada" texto="Al día" /> }
                  </td>
                </tr>
              }
            </tbody>
          </table>
          <app-paginador [page]="r.page" [pageSize]="r.pageSize" [total]="r.total" (cambiar)="buscar($event)" />
        } @else {
          <p class="vacio" data-testid="estado-vacio">No se encontraron clientes.</p>
        }
      }
    </div>
  `,
})
export class ClientesLista {
  private readonly api = inject(ApiService);
  private readonly page = signal(1);
  protected readonly filtro = new FormGroup({
    texto: new FormControl('', { nonNullable: true }),
    activo: new FormControl('activos', { nonNullable: true }),
  });
  protected readonly lista = recurso(() => {
    const { texto, activo } = this.filtro.getRawValue();
    return this.api.buscarClientes({
      texto: texto.trim(),
      activo: activo === 'todos' ? null : activo === 'activos',
      page: this.page(),
      pageSize: 20,
    });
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
