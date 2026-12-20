import { TestBed } from '@angular/core/testing';
import { of } from 'rxjs';

import { ApiService } from '../core/api/api.service';
import { BotonWhatsapp } from './boton-whatsapp';

describe('BotonWhatsapp', () => {
  const url = 'https://wa.me/51900000000?text=Hola';

  function crear() {
    TestBed.configureTestingModule({
      providers: [{ provide: ApiService, useValue: { recordatorio: () => of({ url }) } }],
    });
    const fixture = TestBed.createComponent(BotonWhatsapp);
    fixture.componentRef.setInput('prestamoId', 'p');
    fixture.componentRef.setInput('cuotaId', 'c');
    fixture.detectChanges();
    return fixture;
  }

  afterEach(() => vi.restoreAllMocks());

  it('abre la pestaña en el clic y le asigna la URL', () => {
    const pestana = { opener: {}, location: { href: '' }, close: vi.fn() };
    vi.spyOn(window, 'open').mockReturnValue(pestana as unknown as Window);
    const fixture = crear();

    (fixture.nativeElement as HTMLElement).querySelector('button')!.click();

    expect(pestana.opener).toBeNull();
    expect(pestana.location.href).toBe(url);
  });

  it('ofrece un enlace si el navegador bloquea la ventana', async () => {
    vi.spyOn(window, 'open').mockReturnValue(null);
    const fixture = crear();
    const raiz = fixture.nativeElement as HTMLElement;

    raiz.querySelector('button')!.click();
    await fixture.whenStable();

    expect(raiz.querySelector('a')?.getAttribute('href')).toBe(url);
  });
});
