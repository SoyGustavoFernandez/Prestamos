import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { catchError, map, of } from 'rxjs';

import { AuthService } from './auth.service';

export const conSesion: CanActivateFn = (_ruta, estado) => {
  const auth = inject(AuthService);
  const router = inject(Router);
  if (auth.usuario()) return true;
  return auth.refrescar().pipe(
    map(() => true),
    catchError(() =>
      of(router.createUrlTree(['/login'], { queryParams: { returnUrl: estado.url } })),
    ),
  );
};

export const sinSesion: CanActivateFn = () => {
  const auth = inject(AuthService);
  const router = inject(Router);
  return auth.usuario() ? router.createUrlTree(['/']) : true;
};

/** La API vuelve a comprobarlo en cada petición; esto solo evita mostrar la pantalla. */
export const soloDueno: CanActivateFn = () => {
  const auth = inject(AuthService);
  return auth.usuario()?.esDueno ? true : inject(Router).createUrlTree(['/']);
};

/** Solo admite rutas internas como destino tras iniciar sesión. */
export function destinoSeguro(url: string | undefined | null): string {
  return url && url.startsWith('/') && !url.startsWith('//') && !url.startsWith('/\\') ? url : '/';
}
