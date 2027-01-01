import { Component, computed, inject } from '@angular/core';
import { MatIconModule } from '@angular/material/icon';
import { RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';

import { PieKompila } from '../../shared/pie-kompila';
import { AuthService } from '../auth/auth.service';

/** Barra inferior en celular y tablet; menú lateral desde 1024px. */
@Component({
  selector: 'app-shell',
  imports: [RouterOutlet, RouterLink, RouterLinkActive, MatIconModule, PieKompila],
  templateUrl: './shell.html',
  styleUrl: './shell.scss',
})
export class Shell {
  private readonly fijas = [
    { id: 'tablero', ruta: '/', icono: 'dashboard', texto: 'Tablero', corto: 'Tablero' },
    { id: 'clientes', ruta: '/clientes', icono: 'people', texto: 'Clientes', corto: 'Clientes' },
    { id: 'nuevo-prestamo', ruta: '/prestamos/nuevo', icono: 'add_circle', texto: 'Nuevo préstamo', corto: 'Nuevo' },
    { id: 'configuracion', ruta: '/configuracion', icono: 'settings', texto: 'Configuración', corto: 'Ajustes' },
  ];
  private readonly auth = inject(AuthService);
  protected readonly esCobrador = computed(() => this.auth.usuario()?.rol === 'Cobrador');
  protected readonly secciones = computed(() => {
    if (this.esCobrador()) return this.fijas.filter((s) => s.id === 'tablero' || s.id === 'clientes');
    const reportes = { id: 'reportes', ruta: '/reportes', icono: 'bar_chart', texto: 'Reportes', corto: 'Reportes' };
    const panel = { id: 'panel', ruta: '/panel', icono: 'insights', texto: 'Panel', corto: 'Panel' };
    const menu = [...this.fijas.slice(0, 3), reportes, ...this.fijas.slice(3)];
    return this.auth.usuario()?.esDueno ? [...menu, panel] : menu;
  });

  protected salir() {
    this.auth.salir();
  }
}
