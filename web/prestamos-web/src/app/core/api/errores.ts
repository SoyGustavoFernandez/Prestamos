import { HttpErrorResponse } from '@angular/common/http';

export interface ErrorApi {
  status: number;
  code: string;
  mensaje: string;
  errores: Record<string, string[]>;
  extra: Record<string, unknown>;
}

/** Traduce un ProblemDetails (RFC 7807) a un error legible en español. */
export function leerError(error: unknown): ErrorApi {
  const http = error instanceof HttpErrorResponse ? error : null;
  const cuerpo = (
    http?.error && typeof http.error === 'object' && !(http.error instanceof Blob) ? http.error : {}
  ) as Record<string, unknown>;
  const status = http?.status ?? 0;
  let mensaje = typeof cuerpo['detail'] === 'string' ? cuerpo['detail'] : '';
  if (!mensaje) {
    if (status === 0) mensaje = 'No se pudo conectar. Revise su conexión y vuelva a intentar.';
    else if (status === 404) mensaje = 'No se encontró lo que buscaba.';
    else if (status === 413) mensaje = 'El archivo supera los 10 MB.';
    else if (status === 429) mensaje = 'Demasiados intentos. Espere un momento.';
    else mensaje = 'Ocurrió un error inesperado. Intente nuevamente.';
  }
  return {
    status,
    code: typeof cuerpo['code'] === 'string' ? cuerpo['code'] : '',
    mensaje,
    errores: (cuerpo['errors'] as Record<string, string[]> | undefined) ?? {},
    extra: cuerpo,
  };
}
