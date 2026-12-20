import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';

import { Shell } from './core/layout/shell';

describe('Shell', () => {
  it('muestra las cuatro secciones de navegación', async () => {
    TestBed.configureTestingModule({ imports: [Shell], providers: [provideRouter([])] });
    const fixture = TestBed.createComponent(Shell);
    await fixture.whenStable();

    const enlaces = (fixture.nativeElement as HTMLElement).querySelectorAll('nav a');

    expect(enlaces.length).toBe(4);
  });
});
