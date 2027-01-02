import { JSONContent } from '@tiptap/core';

import { CRONOGRAMA } from './datos';

/**
 * Conversión entre el texto guardado (RN-11 y RN-12) y el documento del editor.
 * Debe interpretar el contrato igual que `GeneradorPdf` en la API.
 */
const MARCADOR = /\{\{([^{}]*)\}\}/g;
// Un asterisco escrito por la persona se guarda como `\*` para no confundirlo con negrita o cursiva.
const ESTILOS = /(?<!\\)\*\*(.+?)(?<!\\)\*\*|(?<!\\)\*(.+?)(?<!\\)\*/gs;

type Claves = ReadonlySet<string>;

function conMarcadores(texto: string, claves: Claves, marca?: string): JSONContent[] {
  const marks = marca ? { marks: [{ type: marca }] } : {};
  const nodos: JSONContent[] = [];
  const agregarTexto = (t: string) => {
    t.split('\n').forEach((linea, i) => {
      if (i > 0) nodos.push({ type: 'hardBreak' });
      if (linea) nodos.push({ type: 'text', text: linea, ...marks });
    });
  };
  let desde = 0;
  for (const m of texto.matchAll(MARCADOR)) {
    const clave = m[1].trim();
    // Uno desconocido queda como texto: la persona lo ve y la API lo rechaza.
    if (!claves.has(clave)) continue;
    agregarTexto(texto.slice(desde, m.index));
    nodos.push({ type: 'marcador', attrs: { clave }, ...marks });
    desde = m.index + m[0].length;
  }
  agregarTexto(texto.slice(desde));
  return nodos;
}

function enLinea(texto: string, claves: Claves): JSONContent[] {
  const nodos: JSONContent[] = [];
  const limpio = (t: string) => t.replaceAll('\\*', '*');
  let desde = 0;
  for (const m of texto.matchAll(ESTILOS)) {
    nodos.push(...conMarcadores(limpio(texto.slice(desde, m.index)), claves));
    nodos.push(...conMarcadores(limpio(m[1] ?? m[2]), claves, m[1] ? 'bold' : 'italic'));
    desde = m.index + m[0].length;
  }
  nodos.push(...conMarcadores(limpio(texto.slice(desde)), claves));
  return nodos;
}

export function leerContrato(markdown: string, claves: Claves): JSONContent {
  const bloques: JSONContent[] = [];
  let parrafo: string[] = [];
  let vacias = 0;
  const cerrar = () => {
    if (parrafo.length) bloques.push({ type: 'paragraph', content: enLinea(parrafo.join('\n'), claves) });
    parrafo = [];
  };
  const agregar = (bloque: JSONContent) => {
    cerrar();
    bloques.push(bloque);
  };
  const elemento = (numero: number | null, texto: string) => {
    cerrar();
    const item = { type: 'listItem', content: [{ type: 'paragraph', content: enLinea(texto, claves) }] };
    const ultimo = bloques.at(-1);
    const sigue =
      numero === null
        ? ultimo?.type === 'bulletList'
        : ultimo?.type === 'orderedList' && ultimo.attrs!['start'] + ultimo.content!.length === numero;
    if (sigue) ultimo!.content!.push(item);
    else if (numero === null) bloques.push({ type: 'bulletList', content: [item] });
    else bloques.push({ type: 'orderedList', attrs: { start: numero }, content: [item] });
  };

  for (const cruda of markdown.replaceAll('\r\n', '\n').split('\n')) {
    const linea = cruda.trim();
    if (!linea) {
      cerrar();
      vacias++;
      continue;
    }
    // Una línea vacía separa bloques; cada dos más son un renglón en blanco.
    if (bloques.length) for (let i = 3; i <= vacias; i += 2) bloques.push({ type: 'paragraph' });
    vacias = 0;
    const titulo = /^(#{1,3})\s+(.+)$/.exec(linea);
    const item = /^(?:-|(\d+)\.)\s+(.+)$/.exec(linea);
    if (linea === `{{${CRONOGRAMA}}}`) agregar({ type: 'cronograma' });
    else if (linea === '---') agregar({ type: 'horizontalRule' });
    else if (titulo) agregar({ type: 'heading', attrs: { level: titulo[1].length }, content: enLinea(titulo[2], claves) });
    else if (item) elemento(item[1] ? Number(item[1]) : null, item[2]);
    else parrafo.push(linea);
  }
  cerrar();
  return { type: 'doc', content: bloques.length ? bloques : [{ type: 'paragraph' }] };
}

function escribirEnLinea(nodos: JSONContent[] = []): string {
  let salida = '';
  let abierta = '';
  const marcar = (nueva: string) => {
    if (nueva === abierta) return;
    salida += abierta + nueva;
    abierta = nueva;
  };
  for (const n of nodos) {
    if (n.type === 'hardBreak') {
      marcar('');
      salida += '\n';
      continue;
    }
    const marca = n.marks?.[0]?.type;
    marcar(marca === 'bold' ? '**' : marca === 'italic' ? '*' : '');
    salida += n.type === 'marcador' ? `{{${n.attrs!['clave']}}}` : (n.text ?? '').replaceAll('*', '\\*');
  }
  marcar('');
  return salida;
}

const unaLinea = (nodos?: JSONContent[]) => escribirEnLinea(nodos).replace(/\s*\n\s*/g, ' ').trim();

export function escribirContrato(doc: JSONContent): string {
  const bloques = (doc.content ?? []).map((b) => {
    switch (b.type) {
      case 'heading': {
        const texto = unaLinea(b.content);
        return texto && `${'#'.repeat(b.attrs!['level'])} ${texto}`;
      }
      case 'bulletList':
      case 'orderedList': {
        const inicio = b.attrs?.['start'] ?? 1;
        return (b.content ?? [])
          .map((item, i) => [b.type === 'bulletList' ? '-' : `${inicio + i}.`, unaLinea(item.content?.[0]?.content)])
          .filter(([, texto]) => texto)
          .map((partes) => partes.join(' '))
          .join('\n');
      }
      case 'horizontalRule':
        return '---';
      case 'cronograma':
        return `{{${CRONOGRAMA}}}`;
      default:
        return escribirEnLinea(b.content)
          .split('\n')
          .map((l) => l.trim())
          .join('\n')
          .trim();
    }
  });
  return bloques.join('\n\n').trim();
}

/** El mensaje es texto plano: cada párrafo es una línea. */
export function leerMensaje(texto: string, claves: Claves): JSONContent {
  return {
    type: 'doc',
    content: texto
      .replaceAll('\r\n', '\n')
      .split('\n')
      .map((linea) => ({ type: 'paragraph', content: conMarcadores(linea, claves) })),
  };
}

export function escribirMensaje(doc: JSONContent): string {
  return (doc.content ?? [])
    .map((p) => (p.content ?? []).map((n) => (n.type === 'marcador' ? `{{${n.attrs!['clave']}}}` : (n.text ?? ''))).join(''))
    .join('\n')
    .trim();
}

/** Mensaje con los datos de ejemplo, partido según la negrita de WhatsApp (`*texto*`). */
export function ejemploMensaje(texto: string, ejemplos: ReadonlyMap<string, string>): { texto: string; negrita: boolean }[] {
  return texto
    .replace(MARCADOR, (todo, clave: string) => ejemplos.get(clave.trim()) ?? todo)
    .split(/(\*[^\s*](?:[^*\n]*[^\s*])?\*)/)
    .map((t, i) => ({ texto: i % 2 ? t.slice(1, -1) : t, negrita: i % 2 === 1 }))
    .filter((t) => t.texto);
}
