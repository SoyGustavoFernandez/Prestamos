import { DOCUMENT } from '@angular/common';
import {
  afterNextRender,
  Component,
  DestroyRef,
  ElementRef,
  inject,
  input,
  output,
  signal,
  viewChild,
} from '@angular/core';

/** Lo mínimo que se usa de Google Identity Services. */
interface GoogleId {
  initialize(opciones: {
    client_id: string;
    callback: (respuesta: { credential: string }) => void;
  }): void;
  renderButton(contenedor: HTMLElement, opciones: Record<string, unknown>): void;
}

type VentanaGoogle = Window & { google?: { accounts: { id: GoogleId } } };

const SCRIPT = 'https://accounts.google.com/gsi/client';

/** Botón oficial de Google. Entrega el ID token; quien lo valida es la API. */
@Component({
  selector: 'app-boton-google',
  template: `
    <div #boton class="boton" data-testid="login-google"></div>
    @if (fallo()) {
      <p role="alert">No se pudo cargar el acceso con Google. Revise su conexión y recargue.</p>
    }
  `,
  styles: `
    .boton {
      display: flex;
      justify-content: center;
      min-height: 44px;
      min-width: 0;
      // El botón de Google tiene ancho fijo: que nunca ensanche la página mientras se redibuja.
      overflow: hidden;
    }
  `,
})
export class BotonGoogle {
  readonly clientId = input.required<string>();
  readonly credencial = output<string>();
  protected readonly fallo = signal(false);
  private readonly boton = viewChild.required<ElementRef<HTMLElement>>('boton');
  private readonly documento = inject(DOCUMENT);
  private observador: ResizeObserver | null = null;
  private ancho = 0;

  constructor() {
    inject(DestroyRef).onDestroy(() => this.observador?.disconnect());
    afterNextRender(() => {
      const ventana = this.documento.defaultView as VentanaGoogle;
      if (ventana.google) return this.pintar(ventana.google.accounts.id);
      const script = this.documento.createElement('script');
      script.src = SCRIPT;
      script.async = true;
      script.onload = () => this.pintar(ventana.google!.accounts.id);
      script.onerror = () => {
        script.remove();
        this.fallo.set(true);
      };
      this.documento.head.appendChild(script);
    });
  }

  private pintar(google: GoogleId) {
    const contenedor = this.boton().nativeElement;
    google.initialize({
      client_id: this.clientId(),
      callback: (r) => this.credencial.emit(r.credential),
    });
    this.dibujar(google, contenedor);
    // Google fija el ancho al dibujar: se redibuja si cambia (girar el celular, achicar la ventana).
    if (typeof ResizeObserver === 'undefined') return;
    this.observador = new ResizeObserver(() => this.dibujar(google, contenedor));
    this.observador.observe(contenedor);
  }

  private dibujar(google: GoogleId, contenedor: HTMLElement) {
    const ancho = Math.min(400, Math.max(200, contenedor.offsetWidth));
    if (ancho === this.ancho) return;
    this.ancho = ancho;
    contenedor.replaceChildren();
    google.renderButton(contenedor, {
      theme: 'outline',
      size: 'large',
      text: 'continue_with',
      locale: 'es',
      width: ancho,
    });
  }
}
