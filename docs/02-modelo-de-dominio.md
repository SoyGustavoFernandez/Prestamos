# Sistema de Control de Préstamos — Modelo de dominio

> Complementa `01-especificacion-funcional.md`. Las reglas RN-xx se refieren a ese documento.

## 1. Agregados y entidades

```
Tenant (agregado)
 ├─ ConfiguracionTenant      (tasas, redondeo, zona horaria, datos del prestamista)
 ├─ PlantillaContrato        (1 activa por tenant, con historial de versiones)
 ├─ PlantillaMensaje         (3: ProximoAVencer, VenceHoy, Vencido)
 ├─ TokenApi                 (tokens de solo lectura para el resumen diario)
 └─ Usuario ── Rol           (MVP: un usuario Administrador por tenant)

Cliente (agregado)

Prestamo (agregado raíz)
 ├─ Cuota            (1..N)
 ├─ Pago             (0..N)
 │   └─ AplicacionPago (pago → cuota: monto a interés y a capital)
 ├─ Contrato         (0..1: PDF generado y/o archivo firmado)
 └─ EventoPrestamo   (historial: creado, pago, anulación, prórroga, renovación, corrección, recordatorio)

RegistroAuditoria (transversal)
```

Todas las entidades persistidas tienen `TenantId` (salvo `Tenant`), `Id` (GUID v7), `CreadoEn`, `CreadoPor`, `ModificadoEn`, `ModificadoPor`.

## 2. Entidades en detalle

### Tenant
| Campo | Tipo | Notas |
|---|---|---|
| Id | Guid | |
| Nombre | string(150) | Nombre comercial del prestamista |
| Estado | enum | Activo, Suspendido |

### ConfiguracionTenant
| Campo | Tipo | Notas |
|---|---|---|
| TasasDisponibles | decimal[] | Por defecto [0.10, 0.15, 0.20] |
| PasoRedondeo | decimal | 0.01 \| 0.10 \| 0.50 \| 1.00 (defecto 0.01) |
| ZonaHoraria | string | IANA, defecto `America/Lima` |
| PeriodoProrrogaFechaLibreMeses | int | Defecto 1 |
| DiasAvisoPrevio | int | Defecto 1 (para plantilla "Próximo a vencer") |
| PrestamistaNombre, PrestamistaDni, PrestamistaDireccion | string | Para el contrato |

### Cliente
| Campo | Tipo | Notas |
|---|---|---|
| Nombres, Apellidos | string(100) | Requeridos |
| Dni | string(8)? | Único por tenant cuando existe |
| Telefono | string(15) | Guardado normalizado `51XXXXXXXXX` |
| Direccion, Referencia | string(250)? | |
| Notas | string(1000)? | |
| Activo | bool | No se borra si tiene préstamos |

### Prestamo
| Campo | Tipo | Notas |
|---|---|---|
| Codigo | string | Correlativo legible por tenant: `P-000123` |
| ClienteId | Guid | |
| Capital | decimal(18,2) | > 0 |
| TipoInteres | enum | Tasa, SinInteres, Manual |
| TasaInteres | decimal(5,4)? | Guardada (snapshot) si TipoInteres = Tasa |
| InteresTotal | decimal(18,2) | Total − Capital |
| Total | decimal(18,2) | |
| Modalidad | enum | Diario, Semanal, Mensual, FechaLibre |
| ReglaMensual | enum? | DiaFijo, FinDeMes (solo Mensual) |
| DiaPagoMensual | int? | 1–31 (si DiaFijo) |
| FormaPagoCapital | enum | Repartido (defecto), AlFinal (RN-15: solo Mensual con Tasa y N ≥ 2; la tasa es mensual) |
| NumeroCuotas | int | FechaLibre = 1 |
| MontoCuotaManual | decimal? | Opcional |
| PasoRedondeoAplicado | decimal | Snapshot de la configuración |
| FechaEntrega | DateOnly | |
| FechaPrimeraCuota | DateOnly | |
| EfectivoEntregado | decimal(18,2) | = Capital, o Capital − saldo descontado si es renovación |
| Estado | enum | ver §3 |
| NumeroProrrogas | int | |
| PrestamoOrigenId | Guid? | Préstamo renovado que dio origen a este |
| PrestamoRenovacionId | Guid? | Préstamo que lo reemplazó |
| Notas | string? | |
| RowVersion | byte[] | Concurrencia optimista |

**Derivados (no almacenados, calculados en consulta):** SaldoPendiente, CapitalPendiente, InteresPendiente, ProximoVencimiento, CuotasPagadas, EstaAtrasado, DiasAtraso, MontoVencido, EsPagoUnico (= cuotas totales generadas originalmente 1).

### Cuota
| Campo | Tipo | Notas |
|---|---|---|
| Numero | int | 1..N; las cuotas creadas por prórroga continúan la numeración |
| FechaVencimiento | DateOnly | |
| FechaVencimientoOriginal | DateOnly | Para auditoría de correcciones |
| MontoCapital | decimal(18,2) | |
| MontoInteres | decimal(18,2) | |
| Monto | decimal(18,2) | = Capital + Interés |
| PagadoCapital | decimal(18,2) | |
| PagadoInteres | decimal(18,2) | |
| InteresCondonado | decimal(18,2) | Perdonado por un pago total anticipado (RN-15); Saldo = Monto − pagado − condonado |
| Estado | enum | Pendiente, Parcial, Pagada, Prorrogada, Anulada |
| FechaPagoCompleto | DateOnly? | |

**Derivados:** Saldo = Monto − PagadoCapital − PagadoInteres − InteresCondonado; Vencida = FechaVencimiento < hoy(tenant) ∧ Saldo > 0; DiasAtraso.

### Pago
| Campo | Tipo | Notas |
|---|---|---|
| FechaPago | DateOnly | |
| Monto | decimal(18,2) | > 0 |
| Medio | enum | Efectivo, Yape, Plin, Transferencia, Otro, LiquidacionRenovacion |
| Tipo | enum | Normal, SoloInteres, LiquidacionRenovacion, LiquidacionAnticipada |
| Nota | string? | |
| Anulado | bool | |
| MotivoAnulacion | string? | |
| AnuladoEn, AnuladoPor | | |

### AplicacionPago
| Campo | Tipo |
|---|---|
| PagoId, CuotaId | Guid |
| MontoInteres | decimal(18,2) |
| MontoCapital | decimal(18,2) |
| InteresCondonado | decimal(18,2) |

En un pago total anticipado, `MontoInteres` puede ser negativo en una cuota futura: es interés adelantado que se reasigna al capital.

### Contrato
| Campo | Tipo | Notas |
|---|---|---|
| PdfGeneradoRuta | string? | Ruta en almacenamiento privado |
| PlantillaVersionUsada | int? | |
| GeneradoEn | DateTime? | |
| ArchivoFirmadoRuta | string? | Imagen o PDF subido |
| ArchivoFirmadoTipo | string? | MIME validado (pdf, jpg, png, webp) |

### PlantillaContrato
| Campo | Tipo | Notas |
|---|---|---|
| Version | int | Se incrementa al guardar |
| Contenido | string | Markdown restringido con marcadores `{{...}}` |
| Activa | bool | |

### PlantillaMensaje
| Campo | Tipo |
|---|---|
| Tipo | enum ProximoAVencer, VenceHoy, Vencido |
| Contenido | string(1000) |

Valores por defecto:
- ProximoAVencer: `Hola {{Cliente.Nombre}}, te recuerdo que el {{Cuota.Fecha}} vence tu cuota {{Cuota.Numero}} de {{Prestamo.NumeroCuotas}} por S/ {{Cuota.Saldo}}. ¡Gracias!`
- VenceHoy: `Hola {{Cliente.Nombre}}, hoy vence tu cuota {{Cuota.Numero}} de {{Prestamo.NumeroCuotas}} por S/ {{Cuota.Saldo}}. ¡Gracias!`
- Vencido: `Hola {{Cliente.Nombre}}, tu cuota del {{Cuota.Fecha}} por S/ {{Cuota.Saldo}} tiene {{DiasAtraso}} día(s) de atraso. Por favor, coordinemos el pago. Saldo total: S/ {{Prestamo.SaldoTotal}}.`

### EventoPrestamo
| Campo | Tipo |
|---|---|
| Tipo | enum Creado, PagoRegistrado, PagoAnulado, Prorrogado, Renovado, FechaCorregida, ContratoGenerado, ContratoAdjuntado, RecordatorioAbierto, Cancelado, Anulado |
| Fecha | DateTime (UTC) |
| Descripcion | string |
| DatosJson | string? |

## 3. Estados

### Préstamo
```
            ┌──────────────► Prorrogado ──┐ (pago solo interés; sigue activo)
            │                    │        │
 Activo ────┼────────────────────┼────────┴──► Cancelado   (saldo = 0)
            │                    │
            ├────────────────────┴───────────► Renovado    (liquidado por renovación)
            │
            └────────────────────────────────► Anulado     (error de registro; sin pagos válidos)
```
- Activo y Prorrogado son estados "vigentes" (aparecen en el tablero).
- "Atrasado" no es estado: es derivado (RN-07).
- Anular un préstamo solo es posible si no tiene pagos válidos.

### Cuota
```
Pendiente ──► Parcial ──► Pagada
    │            │
    └────────────┴──► (anulación de pago revierte a Pendiente/Parcial)
Pendiente ──► Prorrogada   (solo pago único, RN-08)
```

## 4. Algoritmos

### 4.1 Generar cronograma
```
entrada: capital, tipoInteres, tasa?, totalManual?, modalidad, reglaMensual?, dia?,
         n, montoCuotaManual?, paso, fechaPrimeraCuota

total   = Tasa       → round2(capital × (1 + tasa))
          SinInteres → capital
          Manual     → totalManual
interes = total − capital

base    = montoCuotaManual ?? ceilToStep(total / n, paso)
ultima  = total − base × (n − 1)
si ultima <= 0 → error "Reduzca el redondeo o el número de cuotas"

fechaPrimeraCuota por defecto (si el usuario no la cambia):
  Diario     → fechaEntrega + 1 día
  Semanal    → fechaEntrega + 7 días
  Mensual    → fechaEntrega + 1 mes, ajustada a DiaFijo/FinDeMes
  FechaLibre → obligatoria, ingresada por el usuario (> fechaEntrega); sin defecto

fechas:
  Diario     → fechaPrimeraCuota + (i−1) días
  Semanal    → fechaPrimeraCuota + 7·(i−1) días
  Mensual    → DiaFijo:  mes(fechaPrimeraCuota) + (i−1) meses, día = min(dia, díasDelMes)
               FinDeMes: último día del mes(fechaPrimeraCuota) + (i−1) meses
  FechaLibre → n = 1, fecha = fechaPrimeraCuota

capital/interés por cuota:
  ratio = capital / total
  capital_i = round2(monto_i × ratio) para i < n; capital_n = capital − Σ capital_i
  interes_i = monto_i − capital_i
```
Capital al final (RN-15), en lugar de total, base, última y reparto anteriores:

```
interes   = ceilToStep(capital × tasa, paso)      // tasa mensual
capital_i = 0 para i < n; capital_n = capital
monto_i   = capital_i + interes
total     = capital + interes × n
```

`ceilToStep(x, paso) = ceil(x / paso) × paso` usando aritmética `decimal`.

### 4.2 Aplicar pago
```
restante = monto
para cada cuota en cuotas pendientes ordenadas por (FechaVencimiento, Numero):
    a_interes = min(restante, cuota.InteresPendiente); restante −= a_interes
    a_capital = min(restante, cuota.CapitalPendiente); restante −= a_capital
    registrar AplicacionPago; actualizar estado de la cuota
    si restante = 0 → fin
si restante > 0 → error (el pago excede el saldo; validar antes)
si saldo del préstamo = 0 → Estado = Cancelado
```

### 4.3 Prórroga
```
precondición: EsPagoUnico ∧ Estado ∈ {Activo, Prorrogado}
              ∧ cuota vigente sin pagos de capital
monto = cuota.InteresPendiente
registrar Pago(Tipo = SoloInteres) aplicado solo al interés
cuota.Estado = Prorrogada
nueva = Cuota(Numero + 1, capital = cuota.MontoCapital,
              interes = cuota.MontoInteres,
              fecha = cuota.FechaVencimiento + periodo)
periodo = Mensual → 1 mes; FechaLibre → configuración (defecto 1 mes, editable)
prestamo.Estado = Prorrogado; NumeroProrrogas++
```

### 4.3 bis Pago total anticipado (RN-15)
```
precondición: FormaPagoCapital = AlFinal ∧ Estado vigente ∧ saldo > 0 ∧ entrega ≤ fechaPago ≤ hoy
actual   = primera cuota no anulada con FechaVencimiento ≥ fechaPago
vencidas = cuotas abiertas con FechaVencimiento < fechaPago            → se cobra su saldo
mes      = max(0, (MesCompleto ? interés : min(interés, ceilToStep(interés × días / díasPeríodo, paso))) − pagadoInterés)
capital  = capital pendiente de las cuotas abiertas no vencidas
adelanto = min(interés ya pagado de cuotas posteriores, vencido + mes + capital)
monto    = vencido + mes + capital − adelanto
resto del interés → InteresCondonado; todas las cuotas quedan Pagada; Estado = Cancelado
```

### 4.4 Renovación
```
saldo = prestamoAnterior.SaldoPendiente
nuevo = crear préstamo (capital C, condiciones nuevas)
requiere C − saldo > 0
nuevo.EfectivoEntregado = C − saldo
nuevo.PrestamoOrigenId = anterior.Id
registrar Pago(Tipo = LiquidacionRenovacion, Monto = saldo) en el anterior
anterior.Estado = Renovado; anterior.PrestamoRenovacionId = nuevo.Id
todo en una sola transacción
```

## 5. Consultas clave (lado lectura, CQRS)

| Consulta | Uso |
|---|---|
| `ObtenerTablero(fecha)` | Vencidos, hoy, próximos 7 días y totales |
| `ObtenerResumenDiario(dias)` | API externa (token) |
| `BuscarClientes(texto)` | Por nombre, DNI o teléfono |
| `ObtenerDetalleCliente(id)` | Datos + préstamos + totales |
| `ObtenerDetallePrestamo(id)` | Cronograma, pagos, eventos, contrato |
| `PrevisualizarCronograma(...)` | Antes de crear o renovar |
| `PrevisualizarAplicacionPago(prestamoId, monto)` | Antes de confirmar un pago |

Índices sugeridos: `Cuota(TenantId, Estado, FechaVencimiento)`, `Prestamo(TenantId, Estado)`, `Cliente(TenantId, Dni)` único filtrado, `Cliente(TenantId, Apellidos, Nombres)`.
