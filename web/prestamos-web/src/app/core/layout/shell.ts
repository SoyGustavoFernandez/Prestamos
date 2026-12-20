import { Component } from '@angular/core';
import { MatIconModule } from '@angular/material/icon';
import { RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';

/** Barra inferior en celular y tablet; menú lateral desde 1024px. */
@Component({
  selector: 'app-shell',
  imports: [RouterOutlet, RouterLink, RouterLinkActive, MatIconModule],
  templateUrl: './shell.html',
  styleUrl: './shell.scss',
})
export class Shell {
  protected readonly secciones = [
    { ruta: '/', icono: 'dashboard', texto: 'Tablero' },
    { ruta: '/clientes', icono: 'people', texto: 'Clientes' },
    { ruta: '/prestamos/nuevo', icono: 'add_circle', texto: 'Nuevo préstamo' },
    { ruta: '/configuracion', icono: 'settings', texto: 'Configuración' },
  ];
}
