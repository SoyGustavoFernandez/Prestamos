import { inject, Injectable } from '@angular/core';
import { MatSnackBar } from '@angular/material/snack-bar';

@Injectable({ providedIn: 'root' })
export class Notificar {
  private readonly snack = inject(MatSnackBar);

  mostrar(mensaje: string) {
    this.snack.open(mensaje, 'Cerrar', { duration: 5000 });
  }
}

/** Entrega al usuario un archivo descargado con autenticación. */
export function descargar(contenido: Blob, nombre: string) {
  const url = URL.createObjectURL(contenido);
  const enlace = document.createElement('a');
  enlace.href = url;
  enlace.download = nombre;
  document.body.appendChild(enlace);
  enlace.click();
  enlace.remove();
  setTimeout(() => URL.revokeObjectURL(url), 60_000);
}
