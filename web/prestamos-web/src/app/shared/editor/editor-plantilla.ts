import {
  afterNextRender,
  ChangeDetectorRef,
  Component,
  computed,
  DestroyRef,
  ElementRef,
  forwardRef,
  inject,
  input,
  signal,
  viewChild,
  ViewEncapsulation,
} from '@angular/core';
import { ControlValueAccessor, NG_VALUE_ACCESSOR } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatMenuModule } from '@angular/material/menu';
import { Editor, JSONContent } from '@tiptap/core';

import { Dato, GrupoDatos } from './datos';
import { extensiones } from './extensiones';
import { escribirContrato, escribirMensaje, leerContrato, leerMensaje } from './formato';

const ESTILOS = [
  { nivel: 1, nombre: 'Título principal' },
  { nivel: 2, nombre: 'Título de cláusula' },
  { nivel: 3, nombre: 'Subtítulo' },
  { nivel: 0, nombre: 'Texto normal' },
] as const;

/**
 * Editor visual de contratos y mensajes: muestra los datos automáticos como etiquetas y el formato ya aplicado.
 * Su valor es el mismo texto con marcadores que guarda la API.
 */
@Component({
  selector: 'app-editor-plantilla',
  imports: [MatButtonModule, MatIconModule, MatMenuModule],
  encapsulation: ViewEncapsulation.None,
  providers: [{ provide: NG_VALUE_ACCESSOR, useExisting: forwardRef(() => EditorPlantilla), multi: true }],
  templateUrl: './editor-plantilla.html',
  styleUrl: './editor-plantilla.scss',
  host: { '[class.editor-con-ejemplo]': 'ejemplo()', '[class.editor-mensaje]': "modo() === 'mensaje'" },
})
export class EditorPlantilla implements ControlValueAccessor {
  readonly modo = input.required<'contrato' | 'mensaje'>();
  readonly grupos = input.required<GrupoDatos[]>();
  readonly etiqueta = input.required<string>();
  readonly testid = input.required<string>();
  /** Muestra los datos de ejemplo en lugar de las etiquetas, sin permitir cambios. */
  readonly ejemplo = input(false);

  protected readonly estilos = ESTILOS;
  protected readonly activo = signal({ bold: false, italic: false, bulletList: false, orderedList: false });
  protected readonly estilo = signal<string>('Texto normal');
  protected readonly puede = signal({ deshacer: false, rehacer: false, quitar: false });
  private readonly lienzo = viewChild.required<ElementRef<HTMLElement>>('lienzo');
  private readonly datos = computed(
    () => new Map<string, Dato>(this.grupos().flatMap((g) => g.datos.map((d) => [d.clave, d]))),
  );
  private readonly cambios = inject(ChangeDetectorRef);
  private editor?: Editor;
  private valor = '';
  private habilitado = true;
  private alCambiar: (valor: string) => void = () => undefined;
  protected alTocar: () => void = () => undefined;

  constructor() {
    afterNextRender(() => this.crear());
    inject(DestroyRef).onDestroy(() => this.editor?.destroy());
  }

  writeValue(valor: string | null) {
    this.valor = valor ?? '';
    this.editor?.chain().setMeta('addToHistory', false).setContent(this.leer(), { emitUpdate: false }).run();
    this.irAlFinal();
  }

  registerOnChange(fn: (valor: string) => void) {
    this.alCambiar = fn;
  }

  registerOnTouched(fn: () => void) {
    this.alTocar = fn;
  }

  setDisabledState(deshabilitado: boolean) {
    this.habilitado = !deshabilitado;
    this.editor?.setEditable(this.habilitado, false);
  }

  private leer(): JSONContent {
    const claves = new Set(this.datos().keys());
    return this.modo() === 'contrato' ? leerContrato(this.valor, claves) : leerMensaje(this.valor, claves);
  }

  private crear() {
    const contrato = this.modo() === 'contrato';
    this.editor = new Editor({
      element: this.lienzo().nativeElement,
      extensions: extensiones(this.modo(), this.datos()),
      content: this.leer(),
      editable: this.habilitado,
      injectCSS: false,
      editorProps: {
        attributes: {
          role: 'textbox',
          'aria-multiline': 'true',
          'aria-label': this.etiqueta(),
          'data-testid': this.testid(),
        },
      },
      onUpdate: ({ editor }) => {
        this.valor = contrato ? escribirContrato(editor.getJSON()) : escribirMensaje(editor.getJSON());
        this.alCambiar(this.valor);
        // La aplicación no usa zone.js: avisa también a la pantalla que muestra el ejemplo y los errores.
        this.cambios.markForCheck();
      },
      onTransaction: ({ editor }) => this.reflejar(editor),
      onBlur: () => this.alTocar(),
    });
    this.irAlFinal();
  }

  /** Un dato insertado sin haber tocado antes el texto va al final, no delante del título. */
  private irAlFinal() {
    this.editor?.commands.setTextSelection(this.editor.state.doc.content.size);
  }

  private reflejar(editor: Editor) {
    const nivel = editor.isActive('heading') ? editor.getAttributes('heading')['level'] : 0;
    this.estilo.set(ESTILOS.find((e) => e.nivel === nivel)!.nombre);
    this.activo.set({
      bold: editor.isActive('bold'),
      italic: editor.isActive('italic'),
      bulletList: editor.isActive('bulletList'),
      orderedList: editor.isActive('orderedList'),
    });
    this.puede.set({
      deshacer: editor.can().undo(),
      rehacer: editor.can().redo(),
      quitar: !editor.state.selection.empty,
    });
  }

  private orden() {
    // `focus()` de la cadena espera un cuadro: sin esto, la primera tecla iría al menú recién cerrado.
    this.editor!.view.focus();
    return this.editor!.chain().focus();
  }

  protected insertar(clave: string) {
    this.orden().insertContent({ type: 'marcador', attrs: { clave } }).run();
  }

  protected insertarBloque(tipo: 'cronograma' | 'horizontalRule') {
    this.orden().insertContent({ type: tipo }).run();
  }

  protected insertarFirma() {
    const firma: JSONContent[] = [
      { type: 'text', text: '_______________________' },
      { type: 'hardBreak' },
      { type: 'text', text: 'Nombre de quien firma' },
    ];
    this.orden().insertContent({ type: 'paragraph', content: firma }).run();
  }

  protected aplicarEstilo(nivel: 0 | 1 | 2 | 3) {
    if (nivel) this.orden().setHeading({ level: nivel }).run();
    else this.orden().setParagraph().run();
  }

  protected negrita() {
    this.orden().toggleBold().run();
  }

  protected cursiva() {
    this.orden().toggleItalic().run();
  }

  protected lista(numerada: boolean) {
    if (numerada) this.orden().toggleOrderedList().run();
    else this.orden().toggleBulletList().run();
  }

  protected deshacer() {
    this.orden().undo().run();
  }

  protected rehacer() {
    this.orden().redo().run();
  }

  protected quitar() {
    this.orden().deleteSelection().run();
  }
}
