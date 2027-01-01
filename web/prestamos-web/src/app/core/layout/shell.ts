import { Component, computed, inject } from '@angular/core';
import { MatIconModule } from '@angular/material/icon';
import { RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';

import { AuthService } from '../auth/auth.service';

/** Barra inferior en celular y tablet; menú lateral desde 1024px. */
@Component({
  selector: 'app-shell',
  imports: [RouterOutlet, RouterLink, RouterLinkActive, MatIconModule],
  templateUrl: './shell.html',
  styleUrl: './shell.scss',
})
export class Shell {
  private readonly fijas = [
    { id: 'tablero', ruta: '/', icono: 'dashboard', texto: 'Tablero' },
    { id: 'clientes', ruta: '/clientes', icono: 'people', texto: 'Clientes' },
    { id: 'nuevo-prestamo', ruta: '/prestamos/nuevo', icono: 'add_circle', texto: 'Nuevo préstamo' },
    { id: 'configuracion', ruta: '/configuracion', icono: 'settings', texto: 'Configuración' },
  ];
  private readonly auth = inject(AuthService);
  protected readonly secciones = computed(() =>
    this.auth.usuario()?.esDueno
      ? [...this.fijas, { id: 'panel', ruta: '/panel', icono: 'insights', texto: 'Panel' }]
      : this.fijas,
  );
}
