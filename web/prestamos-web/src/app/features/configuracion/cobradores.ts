import { HttpClient } from '@angular/common/http';
import { Component, inject, signal } from '@angular/core';
import { FormControl, FormGroup, FormGroupDirective, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatInputModule } from '@angular/material/input';

import { leerError } from '../../core/api/errores';
import { Notificar } from '../../shared/notificar';

interface Cobrador {
  id: string;
  nombre: string;
  correo: string;
  activo: boolean;
  clientes: number;
}

import { AvisoLimite } from '../../shared/aviso-limite';

@Component({
  selector: 'app-cobradores',
  imports: [AvisoLimite, ReactiveFormsModule, MatButtonModule, MatInputModule],
  template: `
    <section class="tarjeta">
      <h2>Cobradores</h2>
      <p>Ven solo a los clientes que les asigne (desde la ficha de cada cliente) y pueden registrar sus pagos.</p>
      @for (c of lista(); track c.id) {
        <div class="cabecera" data-testid="cobrador-fila">
          <span><strong>{{ c.nombre }}</strong> · {{ c.correo }} · {{ c.clientes }} clientes</span>
          <button mat-stroked-button type="button" (click)="cambiar(c)">{{ c.activo ? 'Quitar acceso' : 'Devolver acceso' }}</button>
        </div>
      }
      <app-aviso-limite recurso="cobradores" (agotado)="sinCupo.set($event)" />
      @if (!sinCupo()) {
      <form class="formulario" [formGroup]="form" #f="ngForm" (ngSubmit)="agregar(f)" novalidate>
        <mat-form-field>
          <mat-label>Nombre</mat-label>
          <input matInput formControlName="nombre" data-testid="cobrador-nombre" required />
        </mat-form-field>
        <mat-form-field>
          <mat-label>Correo</mat-label>
          <input matInput type="email" formControlName="correo" data-testid="cobrador-correo" required />
        </mat-form-field>
        <div class="completo"><button mat-stroked-button type="submit" data-testid="cobrador-agregar">Agregar cobrador</button></div>
      </form>
      }
    </section>
  `,
})
export class Cobradores {
  private readonly http = inject(HttpClient);
  private readonly notificar = inject(Notificar);
  protected readonly lista = signal<Cobrador[]>([]);
  protected readonly sinCupo = signal(false);
  protected readonly form = new FormGroup({
    nombre: new FormControl('', { nonNullable: true, validators: [Validators.required, Validators.minLength(2)] }),
    correo: new FormControl('', { nonNullable: true, validators: [Validators.required, Validators.email] }),
  });

  constructor() {
    this.cargar();
  }

  protected agregar(directiva: FormGroupDirective | unknown) {
    this.form.markAllAsTouched();
    if (this.form.invalid) return;
    this.http.post<void>('/api/v1/cobradores', this.form.getRawValue()).subscribe({
      next: () => {
        (directiva as FormGroupDirective).resetForm();
        this.notificar.mostrar('Le enviamos un correo para que ponga su contraseña.');
        this.cargar();
      },
      error: (e) => this.notificar.mostrar(leerError(e).mensaje),
    });
  }

  protected cambiar(c: Cobrador) {
    this.http.put<void>(`/api/v1/cobradores/${c.id}`, { activo: !c.activo }).subscribe({
      next: () => this.cargar(),
      error: (e) => this.notificar.mostrar(leerError(e).mensaje),
    });
  }

  private cargar() {
    this.http.get<Cobrador[]>('/api/v1/cobradores').subscribe({ next: (l) => this.lista.set(l), error: () => undefined });
  }
}
