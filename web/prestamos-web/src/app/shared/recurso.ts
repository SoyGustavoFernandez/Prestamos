import { DestroyRef, inject, signal } from '@angular/core';
import { Observable, Subscription } from 'rxjs';

import { ErrorApi, leerError } from '../core/api/errores';

/** Estado de una carga: datos, cargando y error. Llamar en un inicializador de componente. */
export function recurso<T>(cargar: () => Observable<T>) {
  const datos = signal<T | null>(null);
  const cargando = signal(false);
  const error = signal<ErrorApi | null>(null);
  let actual: Subscription | null = null;
  inject(DestroyRef).onDestroy(() => actual?.unsubscribe());

  return {
    datos,
    cargando,
    error,
    recargar() {
      actual?.unsubscribe();
      cargando.set(true);
      error.set(null);
      actual = cargar().subscribe({
        next: (valor) => {
          datos.set(valor);
          cargando.set(false);
        },
        error: (e) => {
          error.set(leerError(e));
          cargando.set(false);
        },
      });
    },
  };
}
