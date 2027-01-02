import { Editor } from '@tiptap/core';

import { datosContrato, datosMensaje } from './datos';
import { extensiones } from './extensiones';
import { ejemploMensaje, escribirContrato, escribirMensaje, leerContrato, leerMensaje } from './formato';

const mapa = (grupos: ReturnType<typeof datosContrato>) => new Map(grupos.flatMap((g) => g.datos.map((d) => [d.clave, d])));
const CONTRATO = mapa(datosContrato('2027-01-02'));
const MENSAJE = mapa(datosMensaje('2027-01-02', -3));

/** Ida y vuelta por el esquema real del editor. */
function idaYVuelta(texto: string, modo: 'contrato' | 'mensaje' = 'contrato') {
  const datos = modo === 'contrato' ? CONTRATO : MENSAJE;
  const claves = new Set(datos.keys());
  const editor = new Editor({
    extensions: extensiones(modo, datos),
    content: modo === 'contrato' ? leerContrato(texto, claves) : leerMensaje(texto, claves),
  });
  const salida = modo === 'contrato' ? escribirContrato(editor.getJSON()) : escribirMensaje(editor.getJSON());
  editor.destroy();
  return salida;
}

describe('formato de contratos', () => {
  it.each([
    ['títulos, negrita, cursiva y datos', '# CONTRATO\n\n## Primero: monto\n\n**S/ {{Prestamo.Capital}}** (*{{Prestamo.CapitalEnLetras}}*) el {{Fecha.Hoy}}.'],
    ['tabla de cuotas, separador y firma', '{{Cronograma}}\n\n---\n\n_______________________\nEL PRESTAMISTA'],
    ['listas', '- uno\n- **dos**\n\n3. tres\n4. cuatro\n\n1. otra'],
    ['renglones en blanco', 'Uno\n\n\n\nDos\n\n\n\n\n\nTres'],
    ['asteriscos escritos por la persona', '5 \\* 3 y **a\\*b**'],
    ['estilos seguidos', '**a***b* c'],
    ['datos desconocidos, sin perderlos', 'Hola {{Otro.Dato}}'],
  ])('conserva %s', (_, texto) => expect(idaYVuelta(texto)).toBe(texto));

  it('une las líneas seguidas de una lista y tolera espacios y saltos de Windows', () => {
    expect(idaYVuelta('# Título\r\nTexto {{ Cliente.Nombre }}\r\n- a\r\n\r\n- b')).toBe(
      '# Título\n\nTexto {{Cliente.Nombre}}\n\n- a\n- b',
    );
  });

  it('deja vacío un contrato sin texto', () => expect(idaYVuelta('')).toBe(''));
});

describe('formato de mensajes', () => {
  it('conserva líneas vacías, asteriscos de WhatsApp y datos', () => {
    const texto = 'Hola *{{Cliente.Nombre}}*:\n\n# debes S/ {{Cuota.Saldo}}\n- gracias';
    expect(idaYVuelta(texto, 'mensaje')).toBe(texto);
  });

  it('arma el ejemplo con datos ficticios y la negrita de WhatsApp', () => {
    const ejemplos = new Map([...MENSAJE].map(([clave, d]) => [clave, d.ejemplo]));
    expect(ejemploMensaje('Hola *{{Cliente.Nombre}}*, {{DiasAtraso}} días desde el {{Cuota.Fecha}}', ejemplos)).toEqual([
      { texto: 'Hola ', negrita: false },
      { texto: 'Juan Ejemplo Prueba', negrita: true },
      { texto: ', 3 días desde el 30/12/2026', negrita: false },
    ]);
  });
});
