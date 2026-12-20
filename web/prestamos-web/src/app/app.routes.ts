import { Routes } from '@angular/router';

import { Shell } from './core/layout/shell';

const pendiente = () => import('./features/pendiente/pendiente').then((m) => m.Pendiente);

export const routes: Routes = [
  {
    path: '',
    component: Shell,
    children: [
      { path: '', title: 'Tablero', data: { titulo: 'Tablero' }, loadComponent: pendiente },
      {
        path: 'clientes',
        title: 'Clientes',
        data: { titulo: 'Clientes' },
        loadComponent: pendiente,
      },
      {
        path: 'prestamos/nuevo',
        title: 'Nuevo préstamo',
        data: { titulo: 'Nuevo préstamo' },
        loadComponent: pendiente,
      },
      {
        path: 'configuracion',
        title: 'Configuración',
        data: { titulo: 'Configuración' },
        loadComponent: pendiente,
      },
    ],
  },
  { path: '**', redirectTo: '' },
];
