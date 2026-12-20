import { AbstractControl, FormGroup, ValidationErrors, ValidatorFn } from '@angular/forms';

import { ErrorApi } from '../core/api/errores';
import { leerMonto } from './numeros';

export function montoValido(minimo = 0.01): ValidatorFn {
  return (control: AbstractControl): ValidationErrors | null => {
    if (!control.value) return null;
    const monto = leerMonto(String(control.value));
    if (monto === null) return { monto: true };
    return monto < minimo ? { montoMinimo: minimo } : null;
  };
}

export function mensajeError(control: AbstractControl): string {
  const e = control.errors;
  if (!e) return '';
  if (e['servidor']) return e['servidor'];
  if (e['matDatepickerParse']) return 'Use el formato dd/mm/aaaa.';
  if (e['matDatepickerMin']) return 'La fecha es anterior a la permitida.';
  if (e['matDatepickerMax']) return 'La fecha es posterior a la permitida.';
  if (e['required']) return 'Este campo es obligatorio.';
  if (e['monto']) return 'Ingrese un monto válido, con máximo 2 decimales.';
  if (e['montoMinimo']) return `Debe ser al menos ${e['montoMinimo']}.`;
  if (e['email']) return 'Ingrese un correo válido.';
  if (e['minlength']) return `Mínimo ${e['minlength'].requiredLength} caracteres.`;
  if (e['maxlength']) return `Máximo ${e['maxlength'].requiredLength} caracteres.`;
  if (e['min']) return `El mínimo es ${e['min'].min}.`;
  if (e['max']) return `El máximo es ${e['max'].max}.`;
  if (e['dni']) return 'El DNI debe tener 8 dígitos.';
  if (e['telefono']) return 'Ingrese un celular peruano de 9 dígitos (empieza en 9).';
  if (e['password']) return 'Use al menos 10 caracteres, con mayúscula, minúscula y número.';
  return 'Valor no válido.';
}

/**
 * Coloca los errores del servidor en sus controles y devuelve los mensajes generales
 * (el detalle del error y los campos que no existen en el formulario).
 */
export function aplicarErrores(form: FormGroup, error: ErrorApi): string[] {
  const sueltos: string[] = [];
  for (const [ruta, mensajes] of Object.entries(error.errores)) {
    const control = form.get(ruta.replace(/^nuevo\./, ''));
    if (control) {
      control.setErrors({ servidor: mensajes.join(' ') });
      control.markAsTouched();
    } else {
      sueltos.push(...mensajes);
    }
  }
  const sugerencia = error.extra['sugerencia'];
  return [error.mensaje, ...sueltos, ...(typeof sugerencia === 'string' ? [sugerencia] : [])];
}
