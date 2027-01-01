import { HttpClient } from '@angular/common/http';
import { Component, computed, inject, signal } from '@angular/core';

interface MiPlan {
  plan: 'Gratis' | 'Pago';
  hasta: string | null;
  limites: { prestamosActivos: number; contratos: number; exportacionesMes: number; cobradores: number };
  uso: { prestamosActivos: number; contratos: number; exportacionesMes: number; cobradores: number };
}

const SIN_LIMITE = 999_999;

@Component({
  selector: 'app-mi-plan',
  template: `
    @if (datos(); as d) {
      <section class="tarjeta" data-testid="mi-plan">
        <h2>Mi plan: {{ d.plan === 'Pago' ? 'De pago' : 'Gratuito' }}</h2>
        @if (d.hasta) {
          <p>Vigente hasta el {{ d.hasta.split('-').reverse().join('/') }}.</p>
        }
        <ul>
          @for (f of filas(); track f.nombre) {
            <li>{{ f.nombre }}: <strong>{{ f.uso }}</strong> {{ f.tope }}</li>
          }
        </ul>
      </section>
    }
  `,
})
export class MiPlanResumen {
  protected readonly datos = signal<MiPlan | null>(null);
  protected readonly filas = computed(() => {
    const d = this.datos();
    if (!d) return [];
    const tope = (t: number) => (d.plan === 'Pago' || t >= SIN_LIMITE ? '(sin límite)' : `de ${t}`);
    return [
      { nombre: 'Préstamos activos', uso: d.uso.prestamosActivos, tope: tope(d.limites.prestamosActivos) },
      { nombre: 'Contratos en PDF', uso: d.uso.contratos, tope: tope(d.limites.contratos) },
      { nombre: 'Exportaciones este mes', uso: d.uso.exportacionesMes, tope: tope(d.limites.exportacionesMes) },
      { nombre: 'Cobradores', uso: d.uso.cobradores, tope: tope(d.limites.cobradores) },
    ];
  });

  constructor() {
    inject(HttpClient)
      .get<MiPlan>('/api/v1/plan')
      .subscribe({ next: (d) => this.datos.set(d), error: () => undefined });
  }
}
