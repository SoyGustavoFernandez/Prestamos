# `data-testid` de la aplicación

Los listados son una sola tabla en el DOM (tabla en escritorio, tarjetas bajo 1024 px): no hay elementos duplicados por viewport. Los `data-testid` con prefijo repetido (`cobro`, `cuota-fila`, `pago-fila`…) aparecen una vez por fila.

## Rutas

| Ruta | Pantalla |
|---|---|
| `/login`, `/registro` | Acceso (públicas) |
| `/` | Tablero |
| `/clientes`, `/clientes/nuevo`, `/clientes/:id`, `/clientes/:id/editar` | Clientes. `?volver=prestamo` en `nuevo` continúa hacia el préstamo |
| `/prestamos`, `/prestamos/nuevo?clienteId=`, `/prestamos/:id` | Préstamos |
| `/prestamos/:id/pagar?volver=tablero`, `/prestamos/:id/prorroga`, `/prestamos/:id/renovar`, `/prestamos/:id/liquidar` | Operaciones |
| `/configuracion`, `/configuracion/mensajes`, `/configuracion/contrato`, `/configuracion/tokens` | Configuración |

## Comunes

`nav-tablero`, `nav-clientes`, `nav-nuevo-prestamo`, `nav-configuracion` · `estado-cargando`, `estado-error`, `reintentar`, `estado-vacio`, `error-formulario` · `pagina-anterior`, `pagina-siguiente` · diálogos: `dialogo-motivo`, `dialogo-fecha`, `dialogo-confirmar`, `dialogo-cancelar` · `pie-kompila`.

## Acceso

`login-google`, `google-negocio`, `google-crear` · `login-email`, `login-password`, `login-enviar`, `ir-registro` · `registro-negocio`, `registro-nombre`, `registro-email`, `registro-password`, `registro-enviar` · `cerrar-sesion` (en Configuración).

## Tablero

`total-por-cobrar-hoy`, `total-vencido`, `total-cobrado-hoy`, `total-capital-calle` · secciones `seccion-vencidos`, `seccion-hoy`, `seccion-proximos` · por fila: `cobro`, `cobro-cliente`, `cobro-saldo`, `cobro-pagar`, `whatsapp` (o `whatsapp-enlace` si el navegador bloqueó la ventana) · `ver-prestamos`, `ver-todas-vencidos` / `-hoy` / `-proximos` (solo si hay más de 5 cuotas).

## Clientes

Lista: `clientes-buscar`, `clientes-filtro-activo`, `cliente-nuevo`, `cliente-fila`, `cliente-enlace`. Formulario: `cliente-nombres`, `cliente-apellidos`, `cliente-dni`, `cliente-telefono`, `cliente-direccion`, `cliente-referencia`, `cliente-notas`, `cliente-guardar`. Detalle: `cliente-titulo`, `cliente-saldo`, `cliente-editar`, `cliente-activar`, `cliente-nuevo-prestamo`.

## Préstamos

Lista: `prestamos-codigo`, `prestamos-estado`, `prestamos-modalidad`, `prestamos-atrasado`, `prestamo-nuevo`, `prestamo-fila`, `prestamo-enlace`.

Nuevo (y renovar): `prestamo-buscar-cliente`, `prestamo-opcion-cliente`, `prestamo-cliente-elegido`, `prestamo-cambiar-cliente`, `prestamo-mas-clientes` (los resultados aparecen solo al escribir), `prestamo-cliente-nuevo`, `prestamo-capital`, `prestamo-tipo-interes`, `prestamo-tasa`, `prestamo-total-manual`, `prestamo-cuota-manual`, `prestamo-modalidad`, `prestamo-cuotas`, `prestamo-regla-mensual`, `prestamo-dia-pago`, `prestamo-forma-capital` (solo mensual, con tasa y 2 cuotas o más), `prestamo-forma-capital-ayuda`, `prestamo-fecha-entrega`, `prestamo-fecha-primera`, `prestamo-notas`, `prestamo-previsualizar`, `prestamo-guardar`. Vista previa: `cronograma-vista`, `previa-capital`, `previa-interes`, `previa-total`, `previa-cuota`, `previa-ultima-cuota`, `previa-efectivo`, `previa-fila`.

Detalle: `prestamo-codigo`, `prestamo-estado`, `prestamo-cliente`, `accion-pagar`, `accion-prorroga`, `accion-liquidar` (solo capital al final), `resumen-interes-perdonado`, `cuota-perdonado`, `accion-renovar`, `accion-anular`, `prestamo-origen`, `prestamo-renovacion`, `resumen-saldo`, `resumen-vencido`, `resumen-capital`, `resumen-interes`, `resumen-total`, `resumen-pagado`, `resumen-interes-cobrado`, `resumen-prorrogas`, `resumen-forma-capital` (solo capital al final), `cuota-fila`, `cuota-fecha`, `cuota-saldo`, `cuota-estado`, `cuota-corregir-fecha`, `pago-fila`, `pago-anular`, `eventos`. Contrato: `contrato`, `contrato-estado`, `contrato-generar`, `contrato-descargar`, `contrato-adjuntar`, `contrato-archivo` (input file), `contrato-descargar-firmado`.

Pagar: `pago-saldo`, `pago-monto`, `pago-fecha`, `pago-medio`, `pago-nota`, `pago-vista-previa`, `pago-aplicacion`, `pago-saldo-despues`, `pago-confirmar`.

Prórroga: `prorroga-monto`, `prorroga-nueva-fecha`, `prorroga-nueva-cuota`, `prorroga-fecha-vencimiento` (solo fecha libre), `prorroga-fecha-pago`, `prorroga-medio`, `prorroga-nota`, `prorroga-confirmar`.

Pagar todo hoy: `liquidacion-calculo`, `liquidacion-fecha`, `liquidacion-medio`, `liquidacion-nota`, `liquidacion-vencido`, `liquidacion-interes-mes`, `liquidacion-capital`, `liquidacion-adelantado` (solo si hay descuento), `liquidacion-monto`, `liquidacion-perdonado`, `liquidacion-dias` (solo por días), `liquidacion-confirmar`.

Renovar: `renovacion-saldo`, `renovacion-previsualizar`, `renovacion-descuento`, `renovacion-efectivo`, `renovacion-confirmar` + campos y vista previa de "Nuevo".

## Configuración

General: `config-negocio`, `config-tasa` (uno por tasa), `config-agregar-tasa`, `config-redondeo`, `config-zona`, `config-meses-prorroga`, `config-dias-aviso`, `config-prestamista-nombre`, `config-prestamista-dni`, `config-prestamista-direccion`, `config-guardar`, `ir-mensajes`, `ir-plantilla-contrato`, `ir-tokens`.

Mensajes: `mensaje-<Tipo>`, `mensaje-guardar-<Tipo>`, `mensaje-restaurar-<Tipo>` con `<Tipo>` = `ProximoAVencer`, `VenceHoy`, `Vencido`.

Contrato: `contrato-version`, `plantilla-contenido` (editor visual), `plantilla-contenido-insertar`, `plantilla-contenido-estilo`, `dato-<clave>` (menú de datos, también en mensajes), `plantilla-editar`, `plantilla-ejemplo`, `plantilla-guardar`, `plantilla-vista-previa`, `plantilla-restaurar`, `plantilla-versiones`.

Tokens: `token-nombre`, `token-crear`, `token-valor` (se muestra una sola vez), `token-fila`, `token-revocar`.

## Recuperar contraseña

`login-olvido` (solo con correo configurado) · `/recuperar`: `recuperar-email`, `recuperar-enviar`, `recuperar-enviado` · `/restablecer#token`: `restablecer-password`, `restablecer-guardar`, `restablecer-listo`.
`/registro` puede terminar en `registro-pendiente` (con correo configurado) · `/verificar#token`: `verificar-estado`.
Tablero: `tablero-fecha` (fecha larga bajo el saludo).
Términos: `registro-terminos`, `google-terminos` · Configuración, «Mis datos»: `exportar-datos`, `eliminar-cuenta`, `eliminar-confirmacion`, `eliminar-cuenta-confirmar` · rutas públicas `/terminos`, `/privacidad`.
`mi-plan` (Configuración) · `/panel` (solo dueño): `nav-panel`, `dueno-cuenta`, `dueno-activar-mes`, `dueno-gratis`, `limite-<campo>`, `dueno-guardar-limites`.
`/reportes`: `nav-reportes`, `exportar-excel`, `reporte-mes` · Configuración: `resumen-correo`, `cobrador-fila`, `cobrador-nombre`, `cobrador-correo`, `cobrador-agregar` · ficha de cliente: `cliente-cobrador` · cobrador: `cobrador-salir`.
`/reportes`: `reporte-anio`, `reporte-prestado`, `reporte-cobrado`, `reporte-interes` · `/planes`: `plan-pago`, `quiero-plan`, `periodo-mensual`, `periodo-anual` · `ver-planes` · panel: `precio-mensual`, `precio-anual`, `precio-yape`, `precio-whatsapp`, `dueno-guardar-precios`, `dueno-activar-anio`.
`aviso-limite`: al entrar a Nuevo préstamo, Reportes, la sección de contrato y Cobradores, si queda poco o nada del plan gratuito.
QR: panel `qr-actual`, `qr-archivo` · `/planes`: `qr-pago`, `qr-descargar`.
