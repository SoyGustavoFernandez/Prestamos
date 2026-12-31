import { Component, computed, inject, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { RouterLink } from '@angular/router';

import { ApiService } from '../../core/api/api.service';
import { ConfigService } from '../../core/config.service';
import { BotonWhatsapp } from '../../shared/boton-whatsapp';
import { FechaPipe } from '../../shared/pipes/fecha.pipe';
import { MonedaPipe } from '../../shared/pipes/moneda.pipe';
import { recurso } from '../../shared/recurso';
import { EstadoCarga } from '../../shared/ui';

/** Cuotas visibles por sección antes de «Ver todas». */
const VISIBLES = 5;

@Component({
  selector: 'app-tablero',
  imports: [RouterLink, MatButtonModule, MatIconModule, BotonWhatsapp, FechaPipe, MonedaPipe, EstadoCarga],
  templateUrl: './tablero.html',
  styleUrl: './tablero.scss',
})
export class TableroPagina {
  private readonly api = inject(ApiService);
  protected readonly tablero = recurso(() => this.api.tablero());
  protected readonly saludo = saludar(new Date().getHours());
  private readonly abiertas = signal<ReadonlySet<string>>(new Set());
  protected readonly fechaLarga = computed(() => {
    const t = this.tablero.datos();
    return t ? formatoLargo.format(new Date(`${t.fecha}T00:00:00Z`)) : '';
  });
  protected readonly secciones = computed(() => {
    const t = this.tablero.datos();
    if (!t) return [];
    const abiertas = this.abiertas();
    return [
      { id: 'vencidos', titulo: 'Vencidas', verbo: 'venció', items: t.vencidos, vacio: 'No hay cuotas vencidas.' },
      { id: 'hoy', titulo: 'Para hoy', verbo: 'vence', items: t.hoy, vacio: 'No hay cobros para hoy.' },
      { id: 'proximos', titulo: 'Próximos 7 días', verbo: 'vence', items: t.proximos, vacio: 'No hay cobros en los próximos 7 días.' },
    ].map((s) => ({
      ...s,
      visibles: abiertas.has(s.id) ? s.items : s.items.slice(0, VISIBLES),
      ocultas: abiertas.has(s.id) ? 0 : Math.max(0, s.items.length - VISIBLES),
    }));
  });

  constructor() {
    inject(ConfigService).obtener().subscribe({ error: () => undefined });
    this.tablero.recargar();
  }

  protected verTodas(id: string) {
    this.abiertas.update((a) => new Set(a).add(id));
  }

  protected iniciales(nombre: string) {
    return nombre
      .trim()
      .split(/\s+/)
      .slice(0, 2)
      .map((p) => Array.from(p)[0] ?? '')
      .join('')
      .toUpperCase();
  }
}

const formatoLargo = new Intl.DateTimeFormat('es-PE', {
  weekday: 'long',
  day: 'numeric',
  month: 'long',
  timeZone: 'UTC',
});

function saludar(hora: number) {
  if (hora < 12) return 'Buenos días';
  return hora < 19 ? 'Buenas tardes' : 'Buenas noches';
}
