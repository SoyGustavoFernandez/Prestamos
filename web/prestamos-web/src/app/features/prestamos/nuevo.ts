import { Component, inject, input, OnInit, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { Router, RouterLink } from '@angular/router';
import { catchError, debounceTime, map, of, switchMap } from 'rxjs';

import { ApiService } from '../../core/api/api.service';
import { leerError } from '../../core/api/errores';
import { ClienteResumen, CronogramaPreview } from '../../core/api/models';
import { ConfigService } from '../../core/config.service';
import { aplicarErrores } from '../../shared/formularios';
import { Notificar } from '../../shared/notificar';
import { recurso } from '../../shared/recurso';
import { Aviso, EstadoCarga } from '../../shared/ui';
import { aCondiciones, crearFormCondiciones, enlazarCondiciones } from './condiciones';
import { CondicionesCampos } from './condiciones-campos';
import { CronogramaVista } from './cronograma';

@Component({
  selector: 'app-prestamo-nuevo',
  imports: [ReactiveFormsModule, RouterLink, MatButtonModule, MatIconModule, MatInputModule, Aviso, EstadoCarga, CondicionesCampos, CronogramaVista],
  template: `
    <div class="pagina">
      <h1>Nuevo préstamo</h1>
      <app-estado-carga [cargando]="config.cargando()" [error]="config.error()" (reintentar)="config.recargar()" />
      @if (config.datos(); as cfg) {
        <section class="tarjeta">
          <h2>Cliente</h2>
          @if (cliente(); as c) {
            <div class="cabecera">
              <strong data-testid="prestamo-cliente-elegido">{{ c.nombre }}</strong>
              <button mat-stroked-button type="button" data-testid="prestamo-cambiar-cliente" (click)="elegir(null)">Cambiar</button>
            </div>
          } @else {
            <mat-form-field class="ancho">
              <mat-label>Buscar por nombre, DNI o teléfono</mat-label>
              <input matInput type="search" [formControl]="busqueda" data-testid="prestamo-buscar-cliente" autocomplete="off" />
            </mat-form-field>
            @for (r of resultados(); track r.id) {
              <button mat-button type="button" class="ancho" data-testid="prestamo-opcion-cliente" (click)="elegir({ id: r.id, nombre: r.nombreCompleto })">
                <mat-icon aria-hidden="true">person</mat-icon> {{ r.nombreCompleto }}
              </button>
            } @empty {
              <p class="vacio">No se encontraron clientes activos.</p>
            }
            <a class="enlace" routerLink="/clientes/nuevo" [queryParams]="{ volver: 'prestamo' }" data-testid="prestamo-cliente-nuevo">Registrar cliente nuevo</a>
          }
        </section>
        <form class="pagina" [formGroup]="form" (ngSubmit)="previsualizar()" novalidate>
          <app-condiciones-campos [form]="form" [tasas]="cfg.tasasDisponibles" />
          <app-aviso [mensajes]="mensajes()" />
          <div class="acciones">
            <button mat-stroked-button type="submit" data-testid="prestamo-previsualizar" [disabled]="ocupado()">
              <mat-icon aria-hidden="true">visibility</mat-icon> Ver cronograma
            </button>
            @if (previa()) {
              <button mat-flat-button type="button" data-testid="prestamo-guardar" [disabled]="ocupado() || !cliente()" (click)="guardar()">
                Guardar préstamo
              </button>
            }
          </div>
          @if (previa() && !cliente()) { <p>Elija un cliente para guardar.</p> }
        </form>
        <app-cronograma-vista [cronograma]="previa()" />
      }
    </div>
  `,
})
export class PrestamoNuevo implements OnInit {
  private readonly api = inject(ApiService);
  private readonly router = inject(Router);
  private readonly notificar = inject(Notificar);
  private readonly configuracion = inject(ConfigService);
  readonly clienteId = input<string>();
  protected readonly config = recurso(() => this.configuracion.obtener());
  protected readonly cliente = signal<{ id: string; nombre: string } | null>(null);
  protected readonly resultados = signal<ClienteResumen[]>([]);
  protected readonly previa = signal<CronogramaPreview | null>(null);
  protected readonly ocupado = signal(false);
  protected readonly mensajes = signal<string[]>([]);
  protected readonly busqueda = new FormControl('', { nonNullable: true });
  protected readonly form = crearFormCondiciones(this.configuracion.hoy());

  constructor() {
    enlazarCondiciones(this.form);
    this.form.valueChanges.pipe(takeUntilDestroyed()).subscribe(() => this.previa.set(null));
    this.busqueda.valueChanges
      .pipe(
        debounceTime(300),
        switchMap((texto) => this.buscar(texto)),
        takeUntilDestroyed(),
      )
      .subscribe((r) => this.resultados.set(r));
  }

  private buscar(texto: string) {
    return this.api.buscarClientes({ texto: texto.trim(), activo: true, page: 1, pageSize: 5 }).pipe(
      map((r) => r.items),
      catchError((e) => {
        this.notificar.mostrar(leerError(e).mensaje);
        return of([] as ClienteResumen[]);
      }),
    );
  }

  ngOnInit() {
    this.config.recargar();
    const id = this.clienteId();
    if (id) {
      this.api.cliente(id).subscribe({
        next: (c) => this.cliente.set({ id: c.id, nombre: c.nombreCompleto }),
        error: (e) => this.notificar.mostrar(leerError(e).mensaje),
      });
    } else {
      this.buscar('').subscribe((r) => this.resultados.set(r));
    }
  }

  protected elegir(cliente: { id: string; nombre: string } | null) {
    this.cliente.set(cliente);
    if (!cliente) this.buscar(this.busqueda.value).subscribe((r) => this.resultados.set(r));
  }

  protected previsualizar() {
    this.form.markAllAsTouched();
    if (this.form.invalid || this.ocupado()) return;
    this.ocupado.set(true);
    this.mensajes.set([]);
    this.api.vistaPreviaPrestamo(aCondiciones(this.form)).subscribe({
      next: (p) => {
        this.ocupado.set(false);
        this.previa.set(p);
      },
      error: (e) => this.fallar(e),
    });
  }

  protected guardar() {
    const cliente = this.cliente();
    if (!cliente || this.form.invalid || this.ocupado()) return;
    this.ocupado.set(true);
    this.api.crearPrestamo(aCondiciones(this.form), cliente.id).subscribe({
      next: (p) => {
        this.notificar.mostrar(`Préstamo ${p.codigo} creado.`);
        void this.router.navigate(['/prestamos', p.id]);
      },
      error: (e) => this.fallar(e),
    });
  }

  private fallar(e: unknown) {
    this.ocupado.set(false);
    this.mensajes.set(aplicarErrores(this.form, leerError(e)));
  }
}
