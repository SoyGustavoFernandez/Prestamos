import { HttpErrorResponse, HttpInterceptorFn, HttpRequest } from '@angular/common/http';
import { inject } from '@angular/core';
import { catchError, switchMap, throwError } from 'rxjs';

import { AuthService } from './auth.service';

export const authInterceptor: HttpInterceptorFn = (req, next) => {
  if (!req.url.startsWith('/api/v1/') || /\/auth\/(acceso|google|login|registro|refresh|logout|recuperar|restablecer|verificar)$/.test(req.url)) {
    return next(req);
  }
  const auth = inject(AuthService);
  const conToken = (r: HttpRequest<unknown>) => {
    const token = auth.accessToken();
    return token ? r.clone({ setHeaders: { Authorization: `Bearer ${token}` } }) : r;
  };

  return next(conToken(req)).pipe(
    catchError((error: HttpErrorResponse) => {
      if (error.status !== 401) return throwError(() => error);
      return auth.refrescar().pipe(
        catchError((fallo: HttpErrorResponse) => {
          if (fallo.status === 401) auth.expirar();
          return throwError(() => error);
        }),
        switchMap(() => next(conToken(req))),
      );
    }),
  );
};
