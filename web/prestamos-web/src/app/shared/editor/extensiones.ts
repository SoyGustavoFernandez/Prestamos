import { AnyExtension, mergeAttributes, Node } from '@tiptap/core';
import { Bold } from '@tiptap/extension-bold';
import { Document } from '@tiptap/extension-document';
import { HardBreak } from '@tiptap/extension-hard-break';
import { Heading } from '@tiptap/extension-heading';
import { HorizontalRule } from '@tiptap/extension-horizontal-rule';
import { Italic } from '@tiptap/extension-italic';
import { BulletList, ListItem, ListKeymap, OrderedList } from '@tiptap/extension-list';
import { Paragraph } from '@tiptap/extension-paragraph';
import { Text } from '@tiptap/extension-text';
import { Gapcursor, UndoRedo } from '@tiptap/extensions';

import { Dato } from './datos';

/** Un dato automático: se mueve y se borra entero, como una sola letra. */
const marcador = (datos: ReadonlyMap<string, Dato>) =>
  Node.create({
    name: 'marcador',
    group: 'inline',
    inline: true,
    atom: true,
    addAttributes: () => ({
      clave: {
        default: '',
        parseHTML: (e: HTMLElement) => e.getAttribute('data-clave'),
        renderHTML: (a: Record<string, string>) => ({ 'data-clave': a['clave'] }),
      },
    }),
    // Solo los propios: un dato pegado de otra plantilla podría no existir en esta.
    parseHTML: () => [{ tag: 'span[data-clave]', getAttrs: (e) => datos.has(e.getAttribute('data-clave') ?? '') && null }],
    renderHTML: ({ node, HTMLAttributes }) => {
      const dato = datos.get(node.attrs['clave']);
      return [
        'span',
        mergeAttributes(HTMLAttributes, { class: 'editor-dato' }),
        ['span', { class: 'editor-etiqueta' }, dato?.etiqueta ?? node.attrs['clave']],
        ['span', { class: 'editor-ejemplo' }, dato?.ejemplo ?? ''],
      ];
    },
    renderText: ({ node }) => `{{${node.attrs['clave']}}}`,
  });

const Cronograma = Node.create({
  name: 'cronograma',
  group: 'block',
  atom: true,
  parseHTML: () => [{ tag: 'div[data-cronograma]' }],
  renderHTML: () => [
    'div',
    { 'data-cronograma': '', class: 'editor-cronograma' },
    ['strong', {}, 'Tabla de cuotas'],
    ['span', {}, 'Aquí aparecerán el número, la fecha y el monto de cada cuota.'],
  ],
  renderText: () => '{{Cronograma}}',
});

const CON_ESTILO = '(text | marcador)*';

export function extensiones(modo: 'contrato' | 'mensaje', datos: ReadonlyMap<string, Dato>): AnyExtension[] {
  const comunes = [Paragraph, Text, UndoRedo, marcador(datos)];
  if (modo === 'mensaje') return [Document.extend({ content: 'paragraph+' }), ...comunes];
  return [
    Document,
    ...comunes,
    Gapcursor,
    HardBreak,
    HorizontalRule,
    Cronograma,
    Heading.extend({ content: CON_ESTILO }).configure({ levels: [1, 2, 3] }),
    BulletList,
    OrderedList,
    // El PDF no tiene listas dentro de listas ni saltos dentro de un punto.
    ListItem.extend({
      content: 'paragraph',
      addKeyboardShortcuts() {
        const dividir = () => this.editor.commands.splitListItem(this.name);
        return { Enter: dividir, 'Shift-Enter': dividir };
      },
    }),
    ListKeymap,
    // El PDF no combina negrita y cursiva en el mismo texto.
    Bold.extend({ excludes: '_' }),
    Italic.extend({ excludes: '_' }),
  ];
}
