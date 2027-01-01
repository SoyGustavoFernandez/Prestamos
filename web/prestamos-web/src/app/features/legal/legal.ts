import { Component, inject } from '@angular/core';
import { ActivatedRoute, RouterLink } from '@angular/router';

/**
 * Términos y privacidad. Borrador: debe revisarlo una persona que conozca la ley peruana de protección
 * de datos personales antes de abrir el sistema al público.
 */
@Component({
  selector: 'app-legal',
  imports: [RouterLink],
  template: `
    <main class="pagina estrecha">
      @if (pagina === 'privacidad') {
        <h1>Política de privacidad</h1>
        <h2>Qué datos se guardan</h2>
        <p>De usted: nombre, correo y nombre del negocio. De sus clientes, lo que usted registre: nombres, DNI, teléfono, dirección, préstamos, pagos y contratos.</p>
        <h2>Para qué se usan</h2>
        <p>Solo para prestarle el servicio. No se venden ni se usan para publicidad. El administrador del sistema ve cantidades de uso de cada cuenta, no los datos de sus clientes.</p>
        <h2>Quién responde por los datos de sus clientes</h2>
        <p>Usted decide qué registra de sus clientes y debe contar con su autorización. El sistema los guarda por encargo suyo.</p>
        <h2>Dónde se guardan y por cuánto tiempo</h2>
        <p>En servicios en la nube de Microsoft Azure, fuera del Perú (Brasil). Los correos se envían con el servicio de Google. Se conservan mientras su cuenta exista.</p>
        <h2>Sus derechos</h2>
        <p>Puede descargar sus datos y eliminar su cuenta desde Configuración. Al eliminarla se borran sus datos; las copias de seguridad se depuran después.</p>
      } @else {
        <h1>Términos de uso</h1>
        <h2>El servicio</h2>
        <p>Una herramienta para llevar el control de préstamos. No presta dinero, no cobra por usted ni ofrece asesoría legal o financiera.</p>
        <h2>Su responsabilidad</h2>
        <p>Usted responde por la legalidad de sus préstamos, sus tasas de interés, sus contratos y el trato a sus clientes, y por mantener segura su contraseña.</p>
        <h2>Planes y límites</h2>
        <p>Hay un plan gratuito con límites y planes de pago. Los límites vigentes se muestran en «Mi plan». Al alcanzarlos puede seguir consultando y registrando pagos.</p>
        <h2>Disponibilidad</h2>
        <p>Se procura que funcione siempre, sin garantizarlo. Guarde una copia de su información.</p>
        <h2>Término</h2>
        <p>Puede eliminar su cuenta cuando quiera. Una cuenta que incumpla estos términos puede suspenderse.</p>
      }
      <p><a class="enlace" routerLink="/login">Volver</a></p>
    </main>
  `,
  styles: `
    main {
      margin: 0 auto;
      padding: 24px 16px;
    }
  `,
})
export class Legal {
  protected readonly pagina = inject(ActivatedRoute).snapshot.data['pagina'] as string;
}
