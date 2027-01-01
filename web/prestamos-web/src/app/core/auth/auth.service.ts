import { HttpClient } from '@angular/common/http';
import { inject, Injectable, signal } from '@angular/core';
import { Router } from '@angular/router';
import { finalize, firstValueFrom, from, map, Observable, shareReplay, tap } from 'rxjs';

import { Acceso, AuthResponse, Registro, Usuario } from '../api/models';

const BASE = '/api/v1/auth';

@Injectable({ providedIn: 'root' })
export class AuthService {
  private readonly http = inject(HttpClient);
  private readonly router = inject(Router);

  /** El access token vive solo en memoria. */
  private token: string | null = null;
  private refrescoEnCurso: Observable<AuthResponse> | null = null;
  readonly usuario = signal<Usuario | null>(null);

  accessToken(): string | null {
    return this.token;
  }

  /** Qué formas de entrar ofrece este ambiente. */
  acceso() {
    return this.http.get<Acceso>(`${BASE}/acceso`);
  }

  google(credential: string, nombreNegocio: string | null = null, aceptaTerminos = false) {
    return this.http
      .post<AuthResponse>(`${BASE}/google`, { credential, nombreNegocio, aceptaTerminos })
      .pipe(tap((r) => this.guardar(r)));
  }

  login(email: string, password: string) {
    return this.http
      .post<AuthResponse>(`${BASE}/login`, { email, password })
      .pipe(tap((r) => this.guardar(r)));
  }

  /** `false` si la cuenta quedó pendiente de confirmar el correo. */
  registrar(datos: Registro) {
    return this.http.post<AuthResponse | { verificacionPendiente: boolean }>(`${BASE}/registro`, datos).pipe(
      map((r) => {
        if (!('accessToken' in r)) return false;
        this.guardar(r);
        return true;
      }),
    );
  }

  verificar(token: string) {
    return this.http.post<void>(`${BASE}/verificar`, { token });
  }

  recuperar(email: string) {
    return this.http.post<void>(`${BASE}/recuperar`, { email });
  }

  restablecer(token: string, password: string) {
    return this.http.post<void>(`${BASE}/restablecer`, { token, password });
  }

  /** Descarta la sesión en memoria sin navegar. */
  olvidar() {
    this.token = null;
    this.usuario.set(null);
  }

  /** Un único refresh en curso a la vez (también entre pestañas, si el navegador lo permite). */
  refrescar(): Observable<AuthResponse> {
    this.refrescoEnCurso ??= from(this.pedirRefresco()).pipe(
      tap((r) => this.guardar(r)),
      finalize(() => (this.refrescoEnCurso = null)),
      shareReplay({ bufferSize: 1, refCount: false }),
    );
    return this.refrescoEnCurso;
  }

  salir() {
    this.http.post<void>(`${BASE}/logout`, null).subscribe({
      next: () => this.expirar(false),
      error: () => this.expirar(false),
    });
  }

  /** Olvida la sesión local y vuelve al inicio de sesión. */
  expirar(recordarRuta = true) {
    this.token = null;
    this.usuario.set(null);
    const returnUrl = recordarRuta && this.router.url !== '/' ? this.router.url : null;
    void this.router.navigate(['/login'], { queryParams: { returnUrl } });
  }

  private async pedirRefresco(): Promise<AuthResponse> {
    const pedir = () => firstValueFrom(this.http.post<AuthResponse>(`${BASE}/refresh`, null));
    return 'locks' in navigator
      ? await navigator.locks.request('prestamos-refresh', pedir)
      : await pedir();
  }

  private guardar(r: AuthResponse) {
    this.token = r.accessToken;
    this.usuario.set(r.usuario);
  }
}
