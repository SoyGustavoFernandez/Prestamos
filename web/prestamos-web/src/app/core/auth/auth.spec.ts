import { HttpClient, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';

import { destinoSeguro } from './auth.guard';
import { authInterceptor } from './auth.interceptor';

describe('autenticación', () => {
  it('solo redirige a rutas internas', () => {
    expect(destinoSeguro('/clientes')).toBe('/clientes');
    expect(destinoSeguro('//sitio.example')).toBe('/');
    expect(destinoSeguro('https://sitio.example')).toBe('/');
    expect(destinoSeguro(undefined)).toBe('/');
  });

  it('comparte un solo refresh entre peticiones con 401 y las reintenta', async () => {
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        provideHttpClient(withInterceptors([authInterceptor])),
        provideHttpClientTesting(),
      ],
    });
    const http = TestBed.inject(HttpClient);
    const backend = TestBed.inject(HttpTestingController);
    const respuestas: unknown[] = [];
    http.get('/api/v1/tablero').subscribe((r) => respuestas.push(r));
    http.get('/api/v1/clientes/1').subscribe((r) => respuestas.push(r));

    const no = { status: 401, statusText: 'Unauthorized' };
    backend.expectOne('/api/v1/tablero').flush({}, no);
    backend.expectOne('/api/v1/clientes/1').flush({}, no);
    await new Promise((r) => setTimeout(r));
    backend.expectOne('/api/v1/auth/refresh').flush({ accessToken: 't2', usuario: {} });
    await new Promise((r) => setTimeout(r));

    for (const url of ['/api/v1/tablero', '/api/v1/clientes/1']) {
      const reintento = backend.expectOne(url);
      expect(reintento.request.headers.get('Authorization')).toBe('Bearer t2');
      reintento.flush({ ok: true });
    }
    expect(respuestas.length).toBe(2);
    backend.verify();
  });
});
