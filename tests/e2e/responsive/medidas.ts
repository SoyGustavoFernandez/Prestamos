import type { Page } from '@playwright/test';
import AxeBuilder from '@axe-core/playwright';

export interface Hallazgo {
  pantalla: string;
  tipo: string;
  detalle: string;
}

/** Desbordamiento horizontal: del documento y de cualquier elemento visible fuera del viewport (salvo contenedores con scroll propio). */
export async function medirOverflow(page: Page): Promise<string[]> {
  return page.evaluate(() => {
    const out: string[] = [];
    const de = document.documentElement;
    const vw = de.clientWidth;
    if (de.scrollWidth > vw + 1) out.push(`documento scrollWidth=${de.scrollWidth} > ancho=${vw}`);
    if (document.body.scrollWidth > vw + 1) out.push(`body scrollWidth=${document.body.scrollWidth} > ancho=${vw}`);
    const desc = (e: Element) =>
      `${e.tagName.toLowerCase()}[${e.getAttribute('data-testid') ?? ''}].${(e.getAttribute('class') ?? '').split(/\s+/).slice(0, 2).join('.')} "${(e.textContent ?? '').trim().slice(0, 30)}"`;
    const conScroll = (e: Element) => {
      for (let p = e.parentElement; p; p = p.parentElement) {
        const o = getComputedStyle(p).overflowX;
        if ((o === 'auto' || o === 'scroll' || o === 'hidden' || o === 'clip') && p !== document.body && p !== de) return true;
      }
      return false;
    };
    for (const e of Array.from(document.body.querySelectorAll('*'))) {
      const cs = getComputedStyle(e);
      if (cs.display === 'none' || cs.visibility === 'hidden' || cs.position === 'fixed') continue;
      if (e.closest('svg') && e.tagName !== 'svg') continue;
      const r = e.getBoundingClientRect();
      if (r.width === 0 || r.height === 0) continue;
      // Lo que queda totalmente a la izquierda (cabeceras ocultas, enlace de salto) no genera scroll.
      if (r.right > 0 && (r.right > vw + 1 || r.left < -1) && !conScroll(e)) {
        out.push(`fuera del viewport (${Math.round(r.left)}..${Math.round(r.right)} de ${vw}): ${desc(e)}`);
        if (out.length > 8) break;
      }
    }
    return out;
  });
}

/** Texto cortado: overflow oculto con contenido más ancho que la caja. Las elipsis se listan aparte. */
export async function medirRecortes(page: Page): Promise<string[]> {
  return page.evaluate(() => {
    const out: string[] = [];
    for (const e of Array.from(document.body.querySelectorAll('*'))) {
      const cs = getComputedStyle(e);
      if (cs.display === 'none' || cs.visibility === 'hidden' || e.clientWidth <= 1) continue; // texto solo para lectores
      if (!Array.from(e.childNodes).some((n) => n.nodeType === 3 && (n.textContent ?? '').trim())) continue;
      const d = `${e.tagName.toLowerCase()}[${e.getAttribute('data-testid') ?? ''}] "${(e.textContent ?? '').trim().slice(0, 40)}" scroll=${e.scrollWidth} client=${e.clientWidth}`;
      if (cs.textOverflow === 'ellipsis') {
        if (e.scrollWidth > e.clientWidth + 1) out.push(`(elipsis) ${d}`);
      } else if ((cs.overflowX === 'hidden' || cs.overflowX === 'clip') && e.scrollWidth > e.clientWidth + 1) {
        out.push(d);
      }
      if (out.length > 10) break;
    }
    return out;
  });
}

/** Objetivos interactivos visibles menores de 44x44 px (se exceptúan enlaces en línea dentro de texto). */
export async function medirTactiles(page: Page, minimo = 44): Promise<string[]> {
  return page.evaluate((min) => {
    const out: string[] = [];
    const sel =
      'a[href], button, input:not([type=hidden]), select, textarea, [role=button], [role=tab], [role=checkbox], [role=radio], [role=switch], [role=option], [role=menuitem], mat-select';
    const medidos = new Set<Element>();
    for (const e of Array.from(document.querySelectorAll(sel))) {
      const cs = getComputedStyle(e);
      if (cs.display === 'none' || cs.visibility === 'hidden') continue;
      if (e.closest('[aria-hidden=true], [inert]')) continue;
      let r = e.getBoundingClientRect();
      if (r.width === 0 || r.height === 0) continue;
      if (e instanceof HTMLInputElement && (e.type === 'checkbox' || e.type === 'radio') && Number(cs.opacity) === 0) {
        const cont = e.closest('label, mat-checkbox, mat-radio-button, mat-slide-toggle');
        if (cont) r = cont.getBoundingClientRect();
      }
      // En un campo Material el objetivo táctil es la caja completa: tocarla enfoca o abre el control.
      if (e.matches('input, textarea, mat-select')) r = e.closest('.mat-mdc-text-field-wrapper')?.getBoundingClientRect() ?? r;
      if (r.right <= 0) continue; // fuera de pantalla hasta recibir foco (enlace de salto)
      const padre = e.parentElement?.closest('a[href], button, [role=button], mat-select');
      if (padre && medidos.has(padre)) continue;
      medidos.add(e);
      if (e.tagName === 'A' && cs.display === 'inline' && e.closest('p, li, td')) continue;
      if (r.width < min - 0.5 || r.height < min - 0.5) {
        const txt = (e.textContent || e.getAttribute('aria-label') || '').trim().slice(0, 30);
        out.push(`${e.tagName.toLowerCase()}[${e.getAttribute('data-testid') ?? ''}] ${Math.round(r.width)}x${Math.round(r.height)} "${txt}"`);
      }
    }
    return out;
  }, minimo);
}

/** Auditoría axe-core (WCAG 2.0/2.1 A y AA, incluido contraste). */
export async function axe(page: Page): Promise<{ id: string; impacto: string; nodos: string[] }[]> {
  const r = await new AxeBuilder({ page }).withTags(['wcag2a', 'wcag2aa', 'wcag21a', 'wcag21aa']).analyze();
  return r.violations.map((v) => ({
    id: v.id,
    impacto: v.impact ?? '',
    nodos: v.nodes.slice(0, 4).map((n) => `${n.target.join(' ')} :: ${(n.failureSummary ?? '').split('\n').slice(1, 2).join(' ').trim().slice(0, 140)}`),
  }));
}

/** Recorre con Tab y verifica que cada elemento enfocado muestre un indicador de foco visible y quede en la vista. */
export async function medirFoco(page: Page, pasos = 14): Promise<string[]> {
  await page.evaluate(() => (document.activeElement as HTMLElement | null)?.blur());
  const sin: string[] = [];
  for (let i = 0; i < pasos; i++) {
    await page.keyboard.press('Tab');
    const r = await page.evaluate(() => {
      const e = document.activeElement as HTMLElement | null;
      if (!e || e === document.body) return null;
      const vis = (cs: CSSStyleDeclaration) => cs.outlineStyle !== 'none' && parseFloat(cs.outlineWidth) > 0;
      const cs = getComputedStyle(e);
      let ok = vis(cs) || (cs.boxShadow !== 'none' && /\d/.test(cs.boxShadow));
      for (const pe of ['::before', '::after'] as const) {
        const p = getComputedStyle(e, pe);
        if (p.content !== 'none' && Number(p.opacity) > 0 && ((p.borderTopStyle !== 'none' && parseFloat(p.borderTopWidth) > 0) || vis(p))) ok = true;
      }
      const anc = e.closest('.mdc-text-field--focused, .mat-focused, .mat-mdc-select-focused, .mdc-checkbox, .mdc-radio');
      if (anc && anc !== e && /focus/.test(anc.className)) ok = true;
      const rect = e.getBoundingClientRect();
      return {
        ok,
        enVista: rect.bottom > 0 && rect.top < innerHeight,
        d: `${e.tagName.toLowerCase()}[${e.getAttribute('data-testid') ?? ''}] "${(e.textContent || e.getAttribute('aria-label') || '').trim().slice(0, 25)}"`,
      };
    });
    if (r && !r.ok) sin.push(`sin indicador de foco: ${r.d}`);
    if (r && !r.enVista) sin.push(`foco fuera de la vista: ${r.d}`);
  }
  return sin;
}

/** En celular los listados deben ser tarjetas: ninguna <table> visible con cabecera y filas de tabla. */
export async function medirTablas(page: Page): Promise<{ tablas: number; comoTabla: number; detalle: string[] }> {
  return page.evaluate(() => {
    const detalle: string[] = [];
    let comoTabla = 0;
    const ts = Array.from(document.querySelectorAll('table:not(.mat-calendar-table)')).filter((t) => getComputedStyle(t).display !== 'none');
    for (const t of ts) {
      const thead = t.querySelector('thead');
      const headVisible = !!thead && getComputedStyle(thead).display !== 'none' && thead.getBoundingClientRect().height > 1;
      const tr = t.querySelector('tbody tr');
      const trDisplay = tr ? getComputedStyle(tr).display : '';
      if (getComputedStyle(t).display === 'table' && trDisplay === 'table-row' && headVisible) {
        comoTabla++;
        detalle.push(`tabla "${t.getAttribute('data-testid') ?? t.className}" se ve como tabla (${Math.round(t.getBoundingClientRect().width)}px)`);
      }
    }
    return { tablas: ts.length, comoTabla, detalle };
  });
}
