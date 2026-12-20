import { inject, signal } from '@angular/core';
import { Router } from '@angular/router';

import { ApiService } from '../../core/api/api.service';
import { ErrorApi, leerError } from '../../core/api/errores';
import { PrestamoDetalle } from '../../core/api/models';
import { ConfigService } from '../../core/config.service';
import { Notificar } from '../../shared/notificar';
import { nuevoUuid } from '../../shared/numeros';

/**
 * Base de las operaciones que mueven dinero (pago, prórroga, renovación). La `idempotencyKey`
 * se crea al abrir el formulario y se reutiliza en todos los reintentos.
 * Debe crearse en un inicializador de componente.
 */
export function operacion(id: () => string) {
  const api = inject(ApiService);
  const router = inject(Router);
  const notificar = inject(Notificar);
  const config = inject(ConfigService);
  const prestamo = signal<PrestamoDetalle | null>(null);
  const cargando = signal(true);
  const errorCarga = signal<ErrorApi | null>(null);
  const ocupado = signal(false);
  const mensajes = signal<string[]>([]);
  const clave = nuevoUuid();

  function cargar(alListo?: (p: PrestamoDetalle) => void) {
    cargando.set(true);
    errorCarga.set(null);
    config.obtener().subscribe({ error: () => undefined });
    api.prestamo(id()).subscribe({
      next: (p) => {
        prestamo.set(p);
        cargando.set(false);
        alListo?.(p);
      },
      error: (e) => {
        errorCarga.set(leerError(e));
        cargando.set(false);
      },
    });
  }

  /** Muestra el error; ante `concurrencia` recarga para obtener la versión nueva. */
  function fallar(e: unknown, mapear: (error: ErrorApi) => string[] = (x) => [x.mensaje]) {
    const error = leerError(e);
    ocupado.set(false);
    mensajes.set(mapear(error));
    if (error.code === 'concurrencia') {
      mensajes.set([
        'El préstamo cambió mientras tanto. Se actualizaron los datos: revise y confirme de nuevo.',
      ]);
      api.prestamo(id()).subscribe({ next: (p) => prestamo.set(p) });
    } else if (error.code === 'idempotencia_conflicto') {
      mensajes.set([
        'Esta operación ya se había registrado con otros datos. Revise el préstamo antes de repetirla.',
      ]);
    }
  }

  function terminar(mensaje: string, destino: string[]) {
    notificar.mostrar(mensaje);
    void router.navigate(destino, { replaceUrl: true });
  }

  return { prestamo, cargando, errorCarga, ocupado, mensajes, clave, cargar, fallar, terminar };
}
