# Sistema de Control de Préstamos — Especificación funcional

> Versión 1.0 · 20/12/2026 · Autor: Gustavo Fernández
> Estado: aprobado para MVP

## 1. Contexto y problema

Un prestamista independiente presta dinero a muchas personas con distintas modalidades de pago (diario, semanal, mensual y a fecha libre). Hoy lleva el control por WhatsApp y de memoria, por lo que a veces olvida quién le debe, cuánto y cuándo le toca cobrar, y deja de cobrar a tiempo.

**Objetivo:** un sistema web, usable cómodamente desde el celular, que le diga cada día a quién cobrar, le permita registrar pagos en segundos y le facilite enviar recordatorios por WhatsApp sin cambiar su forma de trabajar.

**Visión de producto:** se construye primero para un prestamista (el primer cliente), pero desde el día uno es **multi-tenant**, para venderse luego como suscripción a otros prestamistas.

## 2. Glosario

| Término | Significado |
|---|---|
| Tenant / Prestamista | Cuenta de un prestamista. Todo dato pertenece a un tenant y nunca es visible para otro. |
| Cliente / Deudor | Persona a la que el prestamista le presta dinero. |
| Préstamo | Dinero entregado a un cliente con condiciones de devolución. |
| Capital | Monto prestado. |
| Interés | Ganancia del prestamista sobre el capital. |
| Total | Capital + interés. Lo que el cliente debe devolver. |
| Cuota | Parte del total con una fecha de vencimiento. Tiene componente de capital y de interés. |
| Pago | Dinero recibido del cliente. Se aplica a una o varias cuotas. |
| Pago único | Préstamo con una sola cuota (mensual de 1 cuota o fecha libre). |
| Prórroga | En un pago único, el cliente paga solo el interés y el capital se corre un período. |
| Renovación | El cliente pide un nuevo préstamo antes de terminar el actual; el saldo pendiente se descuenta del efectivo que recibe. |
| Efectivo entregado | Dinero que realmente sale del bolsillo del prestamista al desembolsar. |

## 3. Alcance

### 3.1 Dentro del MVP

1. Registro, inicio de sesión y configuración del tenant.
2. Gestión de clientes (CRUD, búsqueda).
3. Creación de préstamos con las cuatro modalidades y generación automática del cronograma.
4. Registro de pagos (completos, parciales, adelantados) y anulación de pagos.
5. Prórroga por pago de solo interés (solo pago único).
6. Renovación de préstamos.
7. Tablero diario: Hoy / Vencidos / Próximos 7 días, con totales.
8. Detalle de cliente y de préstamo con historial completo.
9. Botón de recordatorio por WhatsApp con mensaje armado desde plantillas.
10. Plantilla de contrato por tenant y generación de contrato en PDF por préstamo (opcional por préstamo).
11. Adjuntar el contrato firmado escaneado (foto o PDF).
12. Corrección de fecha de una cuota con auditoría.
13. API de solo lectura para un resumen diario externo (token por tenant).
14. Interfaz responsive (celular, tablet, escritorio) e instalable como PWA.

### 3.2 Fuera del MVP (backlog)

- Roles adicionales (cobradores con rutas asignadas). El modelo ya lo soporta; la interfaz no.
- Mora o penalidades por atraso.
- Envío automático de WhatsApp (API oficial de WhatsApp Business).
- Resumen diario enviado al prestamista por WhatsApp o correo.
- Facturación / suscripciones / pasarela de pagos para vender el SaaS.
- Reportes avanzados (gráficos, exportación a Excel).
- Firma electrónica de contratos.

## 4. Reglas de negocio

### RN-01 Multi-tenant
- Todo dato (clientes, préstamos, cuotas, pagos, archivos, plantillas, auditoría) pertenece a exactamente un tenant.
- Ningún usuario puede leer ni modificar datos de otro tenant bajo ninguna circunstancia. Esto se prueba de forma automatizada.

### RN-02 Modalidades de pago
| Modalidad | Generación de cuotas |
|---|---|
| Diario | N cuotas en días calendario consecutivos (incluye domingos y feriados). |
| Semanal | N cuotas cada 7 días. |
| Mensual | N cuotas en un día fijo del mes (1–31) **o** a fin de mes. Si el día no existe en el mes (p. ej. 31 en febrero), se usa el último día de ese mes. |
| Fecha libre | Exactamente 1 cuota en la fecha acordada. |

- El usuario indica la **fecha de entrega** del dinero y la **fecha de la primera cuota**. Valor por defecto de la primera cuota según modalidad (editable):
  - Diario: fecha de entrega + 1 día.
  - Semanal: fecha de entrega + 1 semana.
  - Mensual: fecha de entrega + 1 mes (ajustada al día fijo o a fin de mes según la regla elegida).
  - Fecha libre: **sin valor por defecto**; el usuario debe escribir la fecha obligatoriamente y debe ser posterior a la fecha de entrega.
- Un préstamo mensual de 1 cuota también es pago único.

### RN-03 Interés
Tres formas de definir el total al crear un préstamo:
1. **Tasa del tenant:** el tenant configura sus tasas disponibles (por defecto 10%, 15%, 20%). Total = Capital × (1 + tasa). Interés simple sobre el total, sin importar el plazo (salvo capital al final, RN-15).
2. **Sin interés:** tasa 0%. Total = Capital.
3. **Manual:** el usuario escribe el total (y opcionalmente el monto de cuota). Interés = Total − Capital.

- La tasa o el total usados **se guardan en el préstamo**. Cambiar las tasas del tenant no altera préstamos existentes.

### RN-04 Cálculo de cuotas y redondeo
- Cuota base = Total / N, **redondeada siempre hacia arriba** al paso de redondeo del tenant: S/ 0.01 (por defecto), S/ 0.10, S/ 0.50 o S/ 1.00.
- Las primeras N−1 cuotas tienen la cuota base; la **última** = Total − cuota base × (N−1).
- Si la última cuota resulta ≤ 0, el sistema no permite guardar y sugiere un paso de redondeo menor o menos cuotas.
- Si el usuario ingresó un monto de cuota manual, se usa ese monto con la misma regla para la última.
- Ejemplo: S/ 1,000 al 15% = S/ 1,150 en 30 cuotas diarias, redondeo S/ 0.01 → 29 × S/ 38.34 + 1 × S/ 38.14. Con redondeo S/ 1.00 → 29 × S/ 39 + 1 × S/ 19.

### RN-05 Capital e interés por cuota
- Cada cuota guarda su parte de capital y de interés.
- Reparto proporcional: capital de la cuota = monto de la cuota × (Capital / Total), redondeado a céntimos; la última cuota absorbe la diferencia para que la suma de capitales sea exactamente el Capital.
- En un pago único, capital e interés son exactos (cuota = Capital + Interés).

### RN-06 Aplicación de pagos
- Un pago se aplica a las cuotas pendientes **de la más antigua a la más reciente** (por fecha de vencimiento y luego por número).
- Dentro de una cuota se cubre primero el interés y luego el capital.
- Se permiten pagos parciales: la cuota queda en estado Parcial con su saldo.
- Si el pago excede la cuota, el **excedente adelanta las siguientes cuotas**.
- Un pago no puede superar el saldo total pendiente del préstamo.
- Cada pago registra fecha, monto, medio (Efectivo, Yape, Plin, Transferencia, Otro) y nota opcional.
- Un pago puede **anularse** con un motivo; se revierten sus aplicaciones. Los pagos nunca se borran físicamente.

### RN-07 Atraso
- No hay mora en el MVP.
- Una cuota está **vencida** cuando su fecha de vencimiento es anterior a hoy (zona horaria del tenant, por defecto America/Lima) y su saldo es mayor a 0.
- Un préstamo está **atrasado** si tiene al menos una cuota vencida. Se muestran los días de atraso (desde la cuota vencida más antigua) y el monto vencido.

### RN-08 Prórroga (pago solo de interés)
- Solo disponible si el préstamo es de **pago único** (o de capital al final con solo la última cuota pendiente, RN-15) y su única cuota pendiente no tiene pagos de capital.
- Acción explícita "Pagar solo interés": registra un pago por el monto del interés de la cuota vigente.
- La cuota vigente queda en estado **Prorrogada** (interés pagado, capital no).
- Se crea una nueva cuota con: mismo capital, nuevo interés (igual al interés de la cuota prorrogada), fecha de vencimiento = fecha anterior + 1 período (mensual: +1 mes; fecha libre: +1 mes por defecto, editable en la acción).
- El préstamo pasa a estado **Prorrogado** (sigue activo) y se guarda el número de prórrogas.
- Ejemplo: S/ 1,000 al 15% a un mes → debe S/ 1,150. Paga S/ 150 → se corre un mes y vuelve a deber S/ 1,150.

### RN-09 Renovación
- Disponible para préstamos activos con saldo pendiente.
- El usuario define el nuevo préstamo completo (capital, interés, modalidad, cuotas) como cualquier préstamo nuevo.
- Saldo a descontar = **todo** lo pendiente del préstamo anterior (capital + interés).
- Efectivo entregado = Capital nuevo − Saldo a descontar. Debe ser > 0; si no, no se permite.
- El préstamo anterior se liquida con un pago de tipo **Liquidación por renovación** (no es dinero recibido en mano) y queda en estado **Renovado**, enlazado al nuevo.
- Ejemplo: préstamo de S/ 1,000, pendiente S/ 600. Nuevo préstamo de S/ 1,000 → se entregan S/ 400 en efectivo.

### RN-10 Corrección de fecha
- Se puede cambiar la fecha de vencimiento de una cuota solo para **corregir errores de registro**.
- Requiere motivo y queda en auditoría (usuario, fecha y hora, fecha anterior, fecha nueva).

### RN-11 Contratos
- Cada tenant tiene **su propia plantilla de contrato** con marcadores, por ejemplo: `{{Cliente.Nombre}}`, `{{Cliente.DNI}}`, `{{Cliente.Direccion}}`, `{{Prestamo.Capital}}`, `{{Prestamo.CapitalEnLetras}}`, `{{Prestamo.Total}}`, `{{Prestamo.TasaInteres}}`, `{{Prestamo.Modalidad}}`, `{{Prestamo.NumeroCuotas}}`, `{{Prestamo.MontoCuota}}`, `{{Prestamo.FechaEntrega}}`, `{{Prestamo.FechaPrimeraCuota}}`, `{{Prestamo.FechaUltimaCuota}}`, `{{Prestamista.Nombre}}`, `{{Prestamista.DNI}}`, `{{Fecha.Hoy}}`, `{{Cronograma}}` (tabla de cuotas).
- El contrato es **opcional**: un préstamo puede existir sin contrato.
- Desde el préstamo se puede: generar el PDF desde la plantilla, y adjuntar el contrato firmado (imagen o PDF).
- Al generar se guarda una copia del PDF tal como se generó (no se regenera si luego cambia la plantilla).

### RN-12 Recordatorios por WhatsApp
- Botón en cada cuota pendiente/vencida y en el tablero que abre `https://wa.me/<telefono>?text=<mensaje>`.
- El teléfono se normaliza a formato internacional sin "+" (Perú: 51 + 9 dígitos).
- El mensaje se arma desde plantillas editables del tenant, con tres tipos: **Próximo a vencer**, **Vence hoy**, **Vencido**. Marcadores: `{{Cliente.Nombre}}`, `{{Cuota.Monto}}`, `{{Cuota.Saldo}}`, `{{Cuota.Fecha}}`, `{{Cuota.Numero}}`, `{{Prestamo.NumeroCuotas}}`, `{{Prestamo.SaldoTotal}}`, `{{DiasAtraso}}`.
- Al presionar se registra "recordatorio abierto" con fecha y hora (el sistema no puede confirmar el envío).

### RN-13 Clientes
- Datos: nombres y apellidos, DNI (único por tenant, opcional para casos sin DNI), teléfono/WhatsApp, dirección, referencia, notas.
- No se borra un cliente con préstamos; se desactiva.

### RN-14 Auditoría
- Se audita: creación y anulación de préstamos y pagos, prórrogas, renovaciones, corrección de fechas y cambios de configuración.

### RN-15 Capital al final (solo interés cada mes)
- Las condiciones del préstamo indican la **forma de pago del capital**: **repartido** en las cuotas (por defecto, RN-04 y RN-05) o **al final**. Es independiente de la modalidad como campo.
- "Al final" solo se permite con modalidad **Mensual** (día fijo o fin de mes), interés por **Tasa** mayor que 0 y **N ≥ 2**. En ese caso la tasa es **mensual** y se aplica sobre el capital.
- Interés de cada cuota = Capital × tasa, redondeado hacia arriba al paso de redondeo del tenant.
- Cuotas 1 a N−1: solo interés (capital 0). Cuota N: el mismo interés más todo el capital. Total = Capital + interés × N. No hay monto de cuota manual.
- Pagos (RN-06), anulación, atraso (RN-07) y renovación (RN-09: se descuenta todo lo pendiente) siguen las mismas reglas.
- **Pago total anticipado ("Pagar todo hoy"):** se cobra el saldo de las cuotas vencidas a la fecha de pago, el interés del mes en curso y el capital pendiente; el interés de los meses posteriores se **perdona**. El mes en curso es el de la primera cuota que vence en la fecha de pago o después.
  - Interés del mes: **mes completo** (por defecto) o **por días** = interés del período × días transcurridos / días del período, redondeado hacia arriba al paso y con tope en el interés completo. El período va del vencimiento anterior (o la entrega) al vencimiento en curso. Lo ya pagado de ese mes se descuenta, sin saldo negativo.
  - El interés pagado por adelantado de meses posteriores se descuenta del total (no se devuelve dinero).
  - El préstamo queda Cancelado. El pago puede anularse y restaura las cuotas; mientras exista, no se anulan los pagos anteriores.
  - Ejemplo (100 al 20 % a 3 meses, enero sin pagar): liquidar al vencimiento de febrero = 20 + 20 + 100 = S/ 140, marzo perdonado. Con enero pagado, a mitad de febrero por días = 10 + 100 = S/ 110.
- **Prórroga mensual (excepción a RN-08):** cuando solo queda la última cuota y no tiene pagos de capital, se puede **pagar solo interés**: el capital se corre un mes, tantas veces como haga falta, con la anulación de RN-08.
- Como excepción a RN-03, el interés depende del plazo.
- Ejemplo: S/ 100 al 20 % mensual a 3 meses → S/ 20, S/ 20 y S/ 120 (total S/ 160).

## 5. Historias de usuario (MVP)

Formato: *Como prestamista quiero… para…* + criterios de aceptación.

**HU-01 Tablero diario.** Quiero ver al abrir el sistema a quién debo cobrar hoy, quién está atrasado y qué viene en los próximos 7 días, para no olvidar cobros.
- Secciones: Vencidos (orden: más días de atraso primero), Hoy, Próximos 7 días.
- Cada fila: cliente, nº de cuota/total, monto/saldo, días de atraso, botones "Registrar pago" y "WhatsApp".
- Totales: por cobrar hoy, total vencido, cobrado hoy, capital pendiente en la calle.
- En celular se muestra en tarjetas; en escritorio en tabla.

**HU-02 Registrar cliente.** Quiero registrar los datos de un cliente para tenerlos a mano.
- Validación de DNI (8 dígitos) y teléfono peruano; DNI no repetido en el tenant.

**HU-03 Crear préstamo.** Quiero registrar un préstamo eligiendo modalidad, interés y cuotas, y ver el cronograma antes de guardar.
- Vista previa del cronograma con capital, interés y monto por cuota.
- Aplica RN-02 a RN-05.

**HU-04 Registrar pago.** Quiero registrar un pago en pocos toques desde el tablero o el préstamo.
- Monto sugerido = saldo de la cuota más antigua; editable.
- Muestra a qué cuotas se aplicará antes de confirmar (RN-06).

**HU-05 Anular pago.** Quiero anular un pago registrado por error indicando el motivo.

**HU-06 Pagar solo interés.** Quiero registrar que un cliente de pago único pagó solo el interés para que su deuda se corra un período (RN-08).

**HU-07 Renovar préstamo.** Quiero darle un nuevo préstamo a un cliente descontando lo que me debe y saber cuánto efectivo entregar (RN-09).

**HU-08 Ver cliente y préstamo.** Quiero ver los datos del cliente, sus préstamos (activos e históricos), el cronograma, los pagos y el historial de eventos.

**HU-09 Recordatorio WhatsApp.** Quiero presionar un botón y que se abra WhatsApp con el mensaje listo (RN-12).

**HU-10 Contrato.** Quiero configurar mi plantilla de contrato, generar el PDF de un préstamo y adjuntar el contrato firmado (RN-11).

**HU-11 Configuración.** Quiero configurar mis tasas, paso de redondeo, zona horaria, mis datos de prestamista y las plantillas de mensajes.

**HU-12 Corregir fecha.** Quiero corregir la fecha de una cuota mal registrada dejando constancia (RN-10).

**HU-13 API de resumen.** Quiero un token de solo lectura para que una herramienta externa consulte mi resumen diario.
- `GET /api/v1/resumen-diario?dias=3` → cuotas vencidas, de hoy y de los próximos N días, más la lista de préstamos activos ordenados por próximo vencimiento.

**HU-14 Buscar.** Quiero buscar rápidamente un cliente por nombre, DNI o teléfono.

## 6. Requisitos no funcionales

| Área | Requisito |
|---|---|
| Responsive | Usable sin scroll horizontal desde 320 px de ancho hasta 1920 px+. Mobile-first. Objetivos táctiles ≥ 44 px. Probado en 360×800, 390×844, 768×1024, 1366×768 y 1920×1080. |
| PWA | Instalable en Android/iOS/escritorio, con ícono y pantalla de inicio. |
| Rendimiento | Tablero carga en < 1.5 s con 1,000 préstamos activos en una conexión 4G. |
| Seguridad | Contraseñas con hash (ASP.NET Identity), HTTPS, aislamiento de tenant por filtro global y pruebas, archivos privados servidos solo por endpoints autorizados, rate limiting en login, OWASP Top 10. |
| Datos personales | Cumplimiento de la Ley N.º 29733 (Perú): mínimo necesario, acceso restringido, backups cifrados. |
| Dinero | `decimal` con 2 decimales en todo cálculo y almacenamiento; nunca `float`/`double`. |
| Fechas | Fechas de negocio como `DateOnly`; "hoy" según zona horaria del tenant. |
| Idioma | Interfaz en español (Perú), moneda S/ con formato `S/ 1,234.56`. |
| Disponibilidad | Backups diarios de base de datos y archivos. |
| Accesibilidad | WCAG 2.1 AA en contraste y navegación por teclado. |

## 7. Casos de prueba de referencia

Basados en casos reales (sin datos personales):

1. Diario 30 cuotas, S/ 1,000 al 15%, redondeo S/ 0.01 → 29 × 38.34 + 38.14.
2. Mismo préstamo con redondeo S/ 1.00 → 29 × 39 + 19.
3. Mensual 10 cuotas a fin de mes iniciando en setiembre → 30/09, 31/10, 30/11, 31/12, 31/01, 28/02 (29/02 en bisiesto), 31/03…
4. Mensual día 15, 31 cuotas.
5. Mensual día 31 → en meses de 30 días cae el 30; en febrero, el 28/29.
6. Monto manual: total S/ 6,249.12 en 12 cuotas de S/ 520.76 (sin tasa).
7. Pago parcial: cuota de S/ 549 pagada en dos partes (S/ 500 + S/ 49) → Parcial y luego Pagada.
8. Pago adelantado: cuota pagada 3 días antes del vencimiento.
9. Excedente: cliente diario paga 3 cuotas juntas → se cubren las 3 más antiguas.
10. Fecha libre S/ 600 sin interés con prórroga de un mes.
11. Fecha libre S/ 1,000 al 15% → paga S/ 150 (prórroga), luego paga S/ 1,150 → Cancelado. Interés cobrado total S/ 300.
12. Renovación: pendiente S/ 600, nuevo capital S/ 1,000 → efectivo entregado S/ 400; anterior Renovado.
13. Renovación inválida: pendiente S/ 1,200, nuevo capital S/ 1,000 → bloqueado.
14. Redondeo inválido: total S/ 100 en 30 cuotas con redondeo S/ 1.00 → última ≤ 0 → bloqueado con sugerencia.
15. Aislamiento: usuario del tenant A intenta leer/editar un préstamo del tenant B por ID → 404.
