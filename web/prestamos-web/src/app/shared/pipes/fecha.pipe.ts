import { inject, Pipe, PipeTransform } from '@angular/core';

import { ConfigService } from '../../core/config.service';
import { fechaCorta, fechaHora } from '../fechas';

@Pipe({ name: 'fecha' })
export class FechaPipe implements PipeTransform {
  transform(valor: string | null | undefined): string {
    return fechaCorta(valor);
  }
}

@Pipe({ name: 'fechaHora' })
export class FechaHoraPipe implements PipeTransform {
  private readonly config = inject(ConfigService);

  transform(valor: string | null | undefined): string {
    return fechaHora(valor, this.config.zonaHoraria());
  }
}
