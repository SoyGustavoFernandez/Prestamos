import { Component } from '@angular/core';

/** Firma de Kompila, igual en todos sus productos. */
@Component({
  selector: 'app-pie-kompila',
  template: `
    <footer data-testid="pie-kompila">
      <span>© {{ anio }} Kompila Préstamos</span>
      <a href="https://kompila.pe" target="_blank" rel="noopener">
        <img src="/brand/kompi.webp" width="24" height="24" alt="" />
        Desarrollado por Kompila
      </a>
    </footer>
  `,
  styles: `
    footer {
      display: flex;
      flex-wrap: wrap;
      align-items: center;
      justify-content: center;
      gap: 4px 10px;
      margin-top: 24px;
      padding: 16px 16px 8px;
      border-top: 1px solid var(--mat-sys-outline-variant);
      color: var(--mat-sys-on-surface-variant);
      font-size: 13px;
      line-height: 1.5;
    }

    a {
      display: inline-flex;
      align-items: center;
      gap: 8px;
      min-height: 44px;
      color: var(--mat-sys-primary);
      font-weight: 600;
      text-decoration: none;
    }

    a:hover {
      text-decoration: underline;
    }

    img {
      border-radius: 50%;
      background: var(--mat-sys-secondary-container);
    }

    @media print {
      footer {
        display: none;
      }
    }
  `,
})
export class PieKompila {
  protected readonly anio = new Date().getFullYear();
}
