import { DOCUMENT } from '@angular/common';
import {
  afterNextRender,
  Component,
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
    }
  `,
})
export class BotonGoogle {
  readonly clientId = input.required<string>();
  readonly credencial = output<string>();
  protected readonly fallo = signal(false);
  private readonly boton = viewChild.required<ElementRef<HTMLElement>>('boton');
  private readonly documento = inject(DOCUMENT);

  constructor() {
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
    google.renderButton(contenedor, {
      theme: 'outline',
      size: 'large',
      text: 'continue_with',
      locale: 'es',
      width: Math.min(400, Math.max(200, contenedor.offsetWidth)),
    });
  }
}
