import { Routes } from '@angular/router';

import { conSesion, sinSesion, soloDueno } from './core/auth/auth.guard';
import { Shell } from './core/layout/shell';

export const routes: Routes = [
  {
    path: 'login',
    title: 'Iniciar sesión',
    canActivate: [sinSesion],
    loadComponent: () => import('./features/auth/login').then((m) => m.Login),
  },
  {
    path: 'registro',
    title: 'Crear cuenta',
    canActivate: [sinSesion],
    loadComponent: () => import('./features/auth/registro').then((m) => m.Registro),
  },
  {
    path: 'recuperar',
    title: 'Recuperar contraseña',
    canActivate: [sinSesion],
    loadComponent: () => import('./features/auth/recuperar').then((m) => m.Recuperar),
  },
  { path: 'terminos', title: 'Términos de uso', data: { pagina: 'terminos' }, loadComponent: () => import('./features/legal/legal').then((m) => m.Legal) },
  { path: 'privacidad', title: 'Privacidad', data: { pagina: 'privacidad' }, loadComponent: () => import('./features/legal/legal').then((m) => m.Legal) },
  {
    path: 'verificar',
    title: 'Confirmar correo',
    loadComponent: () => import('./features/auth/verificar').then((m) => m.Verificar),
  },
  {
    path: 'restablecer',
    title: 'Contraseña nueva',
    loadComponent: () => import('./features/auth/restablecer').then((m) => m.Restablecer),
  },
  {
    path: '',
    component: Shell,
    canActivate: [conSesion],
    children: [
      {
        path: '',
        title: 'Tablero',
        loadComponent: () => import('./features/tablero/tablero').then((m) => m.TableroPagina),
      },
      {
        path: 'clientes',
        title: 'Clientes',
        loadComponent: () => import('./features/clientes/lista').then((m) => m.ClientesLista),
      },
      {
        path: 'clientes/nuevo',
        title: 'Nuevo cliente',
        loadComponent: () => import('./features/clientes/formulario').then((m) => m.ClienteForm),
      },
      {
        path: 'clientes/:id',
        title: 'Cliente',
        loadComponent: () =>
          import('./features/clientes/detalle').then((m) => m.ClienteDetallePagina),
      },
      {
        path: 'clientes/:id/editar',
        title: 'Editar cliente',
        loadComponent: () => import('./features/clientes/formulario').then((m) => m.ClienteForm),
      },
      {
        path: 'prestamos',
        title: 'Préstamos',
        loadComponent: () => import('./features/prestamos/lista').then((m) => m.PrestamosLista),
      },
      {
        path: 'prestamos/nuevo',
        title: 'Nuevo préstamo',
        loadComponent: () => import('./features/prestamos/nuevo').then((m) => m.PrestamoNuevo),
      },
      {
        path: 'prestamos/:id',
        title: 'Préstamo',
        loadComponent: () =>
          import('./features/prestamos/detalle').then((m) => m.PrestamoDetallePagina),
      },
      {
        path: 'prestamos/:id/pagar',
        title: 'Registrar pago',
        loadComponent: () => import('./features/prestamos/pagar').then((m) => m.Pagar),
      },
      {
        path: 'prestamos/:id/prorroga',
        title: 'Pagar solo interés',
        loadComponent: () => import('./features/prestamos/prorroga').then((m) => m.Prorroga),
      },
      {
        path: 'prestamos/:id/liquidar',
        title: 'Pagar todo hoy',
        loadComponent: () => import('./features/prestamos/liquidar').then((m) => m.Liquidar),
      },
      {
        path: 'prestamos/:id/renovar',
        title: 'Renovar préstamo',
        loadComponent: () => import('./features/prestamos/renovar').then((m) => m.Renovar),
      },
      {
        path: 'configuracion',
        title: 'Configuración',
        loadComponent: () =>
          import('./features/configuracion/general').then((m) => m.ConfigGeneral),
      },
      {
        path: 'configuracion/mensajes',
        title: 'Plantillas de mensajes',
        loadComponent: () =>
          import('./features/configuracion/mensajes').then((m) => m.ConfigMensajes),
      },
      {
        path: 'configuracion/contrato',
        title: 'Plantilla de contrato',
        loadComponent: () =>
          import('./features/configuracion/contrato').then((m) => m.ConfigContrato),
      },
      {
        path: 'planes',
        title: 'Planes',
        loadComponent: () => import('./features/planes/planes').then((m) => m.PlanesPagina),
      },
      {
        path: 'reportes',
        title: 'Reportes',
        loadComponent: () => import('./features/reportes/reportes').then((m) => m.Reportes),
      },
      {
        path: 'panel',
        title: 'Panel del dueño',
        canActivate: [soloDueno],
        loadComponent: () => import('./features/dueno/panel').then((m) => m.PanelDueno),
      },
      {
        path: 'configuracion/tokens',
        title: 'Tokens de API',
        loadComponent: () => import('./features/configuracion/tokens').then((m) => m.ConfigTokens),
      },
    ],
  },
  { path: '**', redirectTo: '' },
];
