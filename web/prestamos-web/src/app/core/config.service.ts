import { inject, Injectable } from '@angular/core';
import { catchError, Observable, shareReplay, tap, throwError } from 'rxjs';

import { hoyEnZona } from '../shared/fechas';
import { ApiService } from './api/api.service';
import { Configuracion } from './api/models';
import { AuthService } from './auth/auth.service';

/** Configuración del tenant en caché; la zona horaria define el "hoy" de la aplicación. */
@Injectable({ providedIn: 'root' })
export class ConfigService {
  private readonly api = inject(ApiService);
  private readonly auth = inject(AuthService);
  private cache: { tenant: string; valor: Observable<Configuracion> } | null = null;
  private zona = 'America/Lima';

  obtener(): Observable<Configuracion> {
    const tenant = this.auth.usuario()?.tenantId ?? '';
    if (this.cache?.tenant !== tenant) {
      this.cache = {
        tenant,
        valor: this.api.configuracion().pipe(
          tap((c) => (this.zona = c.zonaHoraria)),
          catchError((e) => {
            this.cache = null;
            return throwError(() => e);
          }),
          shareReplay({ bufferSize: 1, refCount: false }),
        ),
      };
    }
    return this.cache.valor;
  }

  invalidar() {
    this.cache = null;
  }

  zonaHoraria(): string {
    return this.zona;
  }

  hoy(): string {
    return hoyEnZona(this.zona);
  }
}
