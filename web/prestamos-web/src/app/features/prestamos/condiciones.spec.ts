import { TestBed } from '@angular/core/testing';

import { aFecha, aIso } from '../../shared/fechas';
import { aCondiciones, crearFormCondiciones, enlazarCondiciones } from './condiciones';

describe('condiciones del préstamo', () => {
  function crear() {
    const form = crearFormCondiciones('2026-12-20');
    TestBed.runInInjectionContext(() => enlazarCondiciones(form));
    return form;
  }

  it('envía null en los campos que no aplican', () => {
    const form = crear();
    form.patchValue({ capital: '1,000', tasaInteres: 0.15, numeroCuotas: 30 });

    expect(form.valid).toBe(true);
    expect(aCondiciones(form)).toEqual({
      capital: 1000,
      tipoInteres: 'Tasa',
      tasaInteres: 0.15,
      totalManual: null,
      modalidad: 'Diario',
      reglaMensual: null,
      diaPagoMensual: null,
      numeroCuotas: 30,
      montoCuotaManual: null,
      formaPagoCapital: 'Repartido',
      fechaEntrega: '2026-12-20',
      fechaPrimeraCuota: '2026-12-21',
      notas: null,
    });
  });

  it('fecha libre no propone fecha y es una sola cuota', () => {
    const form = crear();
    form.patchValue({ capital: '600', tipoInteres: 'SinInteres' });
    form.controls.modalidad.setValue('FechaLibre');

    expect(form.controls.fechaPrimeraCuota.value).toBeNull();
    expect(form.valid).toBe(false);

    form.controls.fechaPrimeraCuota.setValue(aFecha('2027-01-20'));
    expect(form.valid).toBe(true);
    expect(aCondiciones(form).numeroCuotas).toBe(1);
  });

  it('solo ofrece el capital al final en mensual, con tasa y 2 cuotas o más', () => {
    const form = crear();
    const forma = form.controls.formaPagoCapital;
    form.patchValue({ capital: '100', tasaInteres: 0.2 });
    expect(forma.enabled).toBe(false);

    form.controls.modalidad.setValue('Mensual');
    form.patchValue({ numeroCuotas: 3, diaPagoMensual: 15, formaPagoCapital: 'AlFinal' });
    expect(forma.enabled).toBe(true);
    expect(aCondiciones(form).formaPagoCapital).toBe('AlFinal');

    form.controls.numeroCuotas.setValue(1);
    expect(forma.enabled).toBe(false);
    expect(aCondiciones(form).formaPagoCapital).toBe('Repartido');

    form.controls.numeroCuotas.setValue(3);
    form.controls.tipoInteres.setValue('SinInteres');
    expect(forma.enabled).toBe(false);
  });

  it('respeta la primera cuota editada por el usuario', () => {
    const form = crear();
    form.controls.fechaPrimeraCuota.setValue(aFecha('2026-12-28'));
    form.controls.fechaPrimeraCuota.markAsDirty();
    form.controls.fechaEntrega.setValue(aFecha('2026-12-19'));

    expect(aIso(form.controls.fechaPrimeraCuota.value!)).toBe('2026-12-28');
  });
});
