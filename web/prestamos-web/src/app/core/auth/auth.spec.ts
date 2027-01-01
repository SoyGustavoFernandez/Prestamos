import { HttpClient, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';

import { destinoSeguro } from './auth.guard';
import { authInterceptor } from './auth.interceptor';
import { AuthService } from './auth.service';

describe('autenticación', () => {
  describe('acceso con la aplicación dormida', () => {
    const URL_ACCESO = '/api/v1/auth/acceso';
    const preparar = () => {
      vi.useFakeTimers();
      TestBed.configureTestingModule({
        providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting()],
      });
      const resultado = { valor: null as unknown, estado: 0 };
      TestBed.inject(AuthService).acceso().subscribe({
        next: (a) => (resultado.valor = a),
        error: (e) => (resultado.estado = e.status),
      });
      return { resultado, backend: TestBed.inject(HttpTestingController) };
    };
    afterEach(() => vi.useRealTimers());

    it('reintenta los 5xx hasta que responde', () => {
      const { resultado, backend } = preparar();
      for (let i = 0; i < 3; i++) {
        backend.expectOne(URL_ACCESO).flush('', { status: 503, statusText: 'Service Unavailable' });
        vi.advanceTimersByTime(5000);
      }
      backend.expectOne(URL_ACCESO).flush({ conContrasena: true });
      expect(resultado).toEqual({ valor: { conContrasena: true }, estado: 0 });
      backend.verify();
    });

    it('se rinde tras dos minutos de 5xx', () => {
      const { resultado, backend } = preparar();
      for (let i = 0; i < 25; i++) {
        backend.expectOne(URL_ACCESO).flush('', { status: 504, statusText: 'Gateway Timeout' });
        vi.advanceTimersByTime(5000);
      }
      expect(resultado.estado).toBe(504);
      backend.verify();
    });

    it('no reintenta los demás errores', () => {
      const { resultado, backend } = preparar();
      backend.expectOne(URL_ACCESO).flush('', { status: 404, statusText: 'Not Found' });
      vi.advanceTimersByTime(5000);
      expect(resultado.estado).toBe(404);
      backend.verify();
    });
  });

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
