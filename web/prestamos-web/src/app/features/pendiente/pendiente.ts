import { Component, input } from '@angular/core';

/** Marcador de posición hasta que exista la pantalla real. */
@Component({
  selector: 'app-pendiente',
  template: '<h1>{{ titulo() }}</h1><p>Pantalla en construcción.</p>',
})
export class Pendiente {
  readonly titulo = input('');
}
