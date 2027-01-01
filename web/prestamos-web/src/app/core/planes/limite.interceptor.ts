import { HttpErrorResponse, HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { MatSnackBar } from '@angular/material/snack-bar';
import { Router } from '@angular/router';
import { tap } from 'rxjs';

/** Al llegar a un límite del plan, ofrece ir a «Planes». */
export const limiteInterceptor: HttpInterceptorFn = (req, next) => {
  const snack = inject(MatSnackBar);
  const router = inject(Router);
  return next(req).pipe(
    tap({
      error: (e: HttpErrorResponse) => {
        if (e.status !== 409 || e.error?.code !== 'plan_limite') return;
        // Después del aviso de la pantalla, para que este (con el botón) quede visible.
        setTimeout(() =>
          snack
            .open(e.error.detail ?? 'Llegó al límite de su plan.', 'Ver planes', { duration: 10_000 })
            .onAction()
            .subscribe(() => void router.navigateByUrl('/planes')),
        );
      },
    }),
  );
};
