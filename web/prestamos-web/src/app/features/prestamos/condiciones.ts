import { DestroyRef, inject } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { Observable } from 'rxjs';
import { AbstractControl, FormControl, FormGroup, ValidatorFn, Validators } from '@angular/forms';

import { CondicionesPrestamo, FormaPagoCapital, Modalidad, ReglaMensual, TipoInteres } from '../../core/api/models';
import { aFecha, aIso, primeraCuotaPorDefecto } from '../../shared/fechas';
import { montoValido } from '../../shared/formularios';
import { leerMonto } from '../../shared/numeros';

function maximoCapital(c: AbstractControl) {
  return (leerMonto(c.value) ?? 0) > 10_000_000 ? { max: { max: '10,000,000' } } : null;
}

const texto = (...validadores: ValidatorFn[]) =>
  new FormControl('', { nonNullable: true, validators: validadores });

export function crearFormCondiciones(hoy: string) {
  return new FormGroup({
    capital: texto(Validators.required, montoValido(), maximoCapital),
    tipoInteres: new FormControl<TipoInteres>('Tasa', { nonNullable: true }),
    tasaInteres: new FormControl<number | null>(null, Validators.required),
    totalManual: texto(Validators.required, montoValido()),
    modalidad: new FormControl<Modalidad>('Diario', { nonNullable: true }),
    reglaMensual: new FormControl<ReglaMensual>('DiaFijo', { nonNullable: true }),
    diaPagoMensual: new FormControl<number | null>(null, [
      Validators.required,
      Validators.min(1),
      Validators.max(31),
    ]),
    numeroCuotas: new FormControl<number | null>(null, [
      Validators.required,
      Validators.min(1),
      Validators.max(730),
    ]),
    montoCuotaManual: texto(montoValido()),
    formaPagoCapital: new FormControl<FormaPagoCapital>('Repartido', { nonNullable: true }),
    fechaEntrega: new FormControl<Date | null>(aFecha(hoy), Validators.required),
    fechaPrimeraCuota: new FormControl<Date | null>(null, Validators.required),
    notas: texto(Validators.maxLength(1000)),
  });
}

export type FormCondiciones = ReturnType<typeof crearFormCondiciones>;

/** Activa solo los campos que aplican y propone la primera cuota. Llamar en un contexto de inyección. */
export function enlazarCondiciones(form: FormCondiciones) {
  const destroy = inject(DestroyRef);
  const c = form.controls;
  const activar = (control: AbstractControl, si: boolean) => {
    if (si === control.disabled) control[si ? 'enable' : 'disable']({ emitEvent: false });
  };
  const ajustar = () => {
    const tipo = c.tipoInteres.value;
    const modalidad = c.modalidad.value;
    const mensual = modalidad === 'Mensual';
    activar(c.tasaInteres, tipo === 'Tasa');
    activar(c.totalManual, tipo === 'Manual');
    activar(c.montoCuotaManual, tipo === 'Manual');
    activar(c.reglaMensual, mensual);
    activar(c.diaPagoMensual, mensual && c.reglaMensual.value === 'DiaFijo');
    activar(c.numeroCuotas, modalidad !== 'FechaLibre');
    // Solo interés (RN-15): mensual, con tasa y al menos 2 cuotas.
    activar(c.formaPagoCapital, mensual && tipo === 'Tasa' && c.numeroCuotas.value !== 1);
  };
  const proponer = () => {
    const entrega = c.fechaEntrega.value;
    if (c.fechaPrimeraCuota.dirty || !entrega || Number.isNaN(entrega.getTime())) return;
    c.fechaPrimeraCuota.setValue(
      primeraCuotaPorDefecto(entrega, c.modalidad.value, c.reglaMensual.value, c.diaPagoMensual.value),
    );
  };
  const alAjustar: Observable<unknown>[] = [
    c.tipoInteres.valueChanges,
    c.modalidad.valueChanges,
    c.reglaMensual.valueChanges,
    c.numeroCuotas.valueChanges,
  ];
  for (const cambios of alAjustar) cambios.pipe(takeUntilDestroyed(destroy)).subscribe(ajustar);
  c.modalidad.valueChanges.pipe(takeUntilDestroyed(destroy)).subscribe(() => {
    c.fechaPrimeraCuota.markAsPristine();
    proponer();
  });
  const alProponer: Observable<unknown>[] = [
    c.fechaEntrega.valueChanges,
    c.reglaMensual.valueChanges,
    c.diaPagoMensual.valueChanges,
  ];
  for (const cambios of alProponer) cambios.pipe(takeUntilDestroyed(destroy)).subscribe(proponer);
  ajustar();
  proponer();
}

/** Los campos deshabilitados (que no aplican) se envían como `null`. */
export function aCondiciones(form: FormCondiciones): CondicionesPrestamo {
  const v = form.getRawValue();
  const c = form.controls;
  const libre = v.modalidad === 'FechaLibre';
  return {
    capital: leerMonto(v.capital)!,
    tipoInteres: v.tipoInteres,
    tasaInteres: c.tasaInteres.enabled ? v.tasaInteres : null,
    totalManual: c.totalManual.enabled ? leerMonto(v.totalManual) : null,
    modalidad: v.modalidad,
    reglaMensual: c.reglaMensual.enabled ? v.reglaMensual : null,
    diaPagoMensual: c.diaPagoMensual.enabled ? Number(v.diaPagoMensual) : null,
    numeroCuotas: libre ? 1 : Number(v.numeroCuotas),
    montoCuotaManual: c.montoCuotaManual.enabled ? leerMonto(v.montoCuotaManual) : null,
    formaPagoCapital: c.formaPagoCapital.enabled ? v.formaPagoCapital : 'Repartido',
    fechaEntrega: aIso(v.fechaEntrega!),
    fechaPrimeraCuota: v.fechaPrimeraCuota ? aIso(v.fechaPrimeraCuota) : null,
    notas: v.notas.trim() || null,
  };
}
