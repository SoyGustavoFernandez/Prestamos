import { Component } from '@angular/core';

import { PieKompila } from '../../shared/pie-kompila';

/** Marco de inicio de sesión y registro: presentación a la izquierda, formulario a la derecha. */
@Component({
  selector: 'app-acceso-marco',
  imports: [PieKompila],
  template: `
    <aside aria-label="Acerca de Préstamos">
      <div class="marca"><span aria-hidden="true">S/</span>Préstamos</div>
      <p class="lema">Quién le debe, cuánto y desde cuándo.</p>
      <ul>
        <li><strong>Sepa a quién cobrar hoy</strong>Cuotas vencidas y por vencer en una sola pantalla.</li>
        <li><strong>Recuerde por WhatsApp</strong>El mensaje sale ya escrito; usted lo revisa y lo envía.</li>
        <li><strong>Contrato en PDF</strong>Listo para firmar desde cada préstamo.</li>
      </ul>
    </aside>
    <main>
      <div class="contenido">
        <ng-content />
        <app-pie-kompila />
      </div>
    </main>
  `,
  styles: `
    :host {
      display: grid;
      grid-template-columns: minmax(0, 1fr);
      grid-template-rows: auto 1fr;
      min-height: 100dvh;
    }

    aside {
      display: flex;
      flex-direction: column;
      justify-content: space-between;
      gap: 12px;
      padding: 24px 20px;
      background: var(--mat-sys-primary);
      color: var(--mat-sys-on-primary);
    }

    .marca {
      display: flex;
      align-items: center;
      gap: 10px;
      font: var(--mat-sys-title-large);
      font-family: var(--letra-titulos);
      font-weight: 700;

      span {
        display: grid;
        place-items: center;
        width: 38px;
        height: 38px;
        border-radius: 11px;
        background: var(--mat-sys-on-primary);
        color: var(--mat-sys-primary);
        font-size: 15px;
      }
    }

    .lema {
      margin: 0;
      max-width: 11em;
      font-size: 1.625rem;
      font-weight: 700;
      line-height: 1.1;
      letter-spacing: -0.03em;
    }

    ul {
      display: none;
      gap: 18px;
      margin: 0;
      padding: 0;
      list-style: none;
    }

    li {
      padding-top: 14px;
      border-top: 1px solid color-mix(in srgb, currentColor 20%, transparent);
      color: var(--mat-sys-primary-container);
    }

    strong {
      display: block;
      color: var(--mat-sys-on-primary);
    }

    main {
      display: flex;
      justify-content: center;
      align-items: flex-start;
      padding: 28px 20px;
      background: var(--mat-sys-surface-container-lowest);
    }

    main,
    .contenido {
      min-width: 0;
    }

    .contenido {
      width: 100%;
      max-width: 380px;
    }

    @media (min-width: 900px) {
      :host {
        grid-template-columns: minmax(0, 1.05fr) minmax(0, 1fr);
        grid-template-rows: auto;
      }

      aside {
        padding: 48px;
        gap: 32px;
      }

      .lema {
        font-size: 2.75rem;
      }

      ul {
        display: grid;
      }

      main {
        align-items: center;
        padding: 40px 24px;
      }
    }
  `,
})
export class AccesoMarco {}
