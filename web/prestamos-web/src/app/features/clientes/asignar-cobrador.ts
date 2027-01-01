import { HttpClient } from '@angular/common/http';
import { Component, inject, input, OnInit, signal } from '@angular/core';
import { MatSelectModule } from '@angular/material/select';

import { leerError } from '../../core/api/errores';
import { AuthService } from '../../core/auth/auth.service';
import { Notificar } from '../../shared/notificar';

@Component({
  selector: 'app-asignar-cobrador',
  imports: [MatSelectModule],
  template: `
    @if (cobradores().length) {
      <mat-form-field>
        <mat-label>Cobrador</mat-label>
        <mat-select data-testid="cliente-cobrador" [value]="asignado()" (selectionChange)="asignar($event.value)">
          <mat-option [value]="null">Sin cobrador</mat-option>
          @for (c of cobradores(); track c.id) {
            <mat-option [value]="c.id">{{ c.nombre }}</mat-option>
          }
        </mat-select>
      </mat-form-field>
    }
  `,
})
export class AsignarCobrador implements OnInit {
  private readonly http = inject(HttpClient);
  private readonly auth = inject(AuthService);
  private readonly notificar = inject(Notificar);
  readonly clienteId = input.required<string>();
  protected readonly cobradores = signal<{ id: string; nombre: string; activo: boolean }[]>([]);
  protected readonly asignado = signal<string | null>(null);

  ngOnInit() {
    if (this.auth.usuario()?.rol === 'Cobrador') return;
    this.http.get<{ id: string; nombre: string; activo: boolean }[]>('/api/v1/cobradores').subscribe((l) => this.cobradores.set(l.filter((c) => c.activo)));
    this.http.get<{ cobradorId: string | null }>(`/api/v1/clientes/${this.clienteId()}/cobrador`).subscribe((r) => this.asignado.set(r.cobradorId));
  }

  protected asignar(cobradorId: string | null) {
    this.http.put<void>(`/api/v1/clientes/${this.clienteId()}/cobrador`, { cobradorId }).subscribe({
      next: () => this.notificar.mostrar('Cobrador actualizado.'),
      error: (e) => this.notificar.mostrar(leerError(e).mensaje),
    });
  }
}
