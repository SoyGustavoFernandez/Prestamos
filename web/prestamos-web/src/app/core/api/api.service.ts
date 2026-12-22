import { HttpClient, HttpParams } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';

import * as m from './models';

const BASE = '/api/v1';

@Injectable({ providedIn: 'root' })
export class ApiService {
  private readonly http = inject(HttpClient);

  tablero() {
    return this.http.get<m.Tablero>(`${BASE}/tablero`);
  }

  // Configuración y plantillas
  configuracion() {
    return this.http.get<m.Configuracion>(`${BASE}/configuracion`);
  }
  guardarConfiguracion(c: m.Configuracion) {
    return this.http.put<m.Configuracion>(`${BASE}/configuracion`, c);
  }
  plantillasMensaje() {
    return this.http.get<m.PlantillaMensaje[]>(`${BASE}/plantillas-mensaje`);
  }
  guardarPlantillaMensaje(tipo: m.TipoMensaje, contenido: string) {
    return this.http.put<m.PlantillaMensaje>(`${BASE}/plantillas-mensaje/${tipo}`, { contenido });
  }
  restaurarPlantillaMensaje(tipo: m.TipoMensaje) {
    return this.http.post<m.PlantillaMensaje>(`${BASE}/plantillas-mensaje/${tipo}/restaurar`, null);
  }
  plantillaContrato() {
    return this.http.get<m.PlantillaContrato>(`${BASE}/plantilla-contrato`);
  }
  guardarPlantillaContrato(contenido: string) {
    return this.http.put<m.PlantillaContrato>(`${BASE}/plantilla-contrato`, { contenido });
  }
  versionesPlantillaContrato() {
    return this.http.get<m.VersionPlantilla[]>(`${BASE}/plantilla-contrato/versiones`);
  }
  restaurarPlantillaContrato() {
    return this.http.post<m.PlantillaContrato>(`${BASE}/plantilla-contrato/restaurar`, null);
  }
  vistaPreviaPlantillaContrato(contenido: string) {
    return this.http.post(
      `${BASE}/plantilla-contrato/vista-previa`,
      { contenido },
      { responseType: 'blob' },
    );
  }

  // Tokens de API
  tokens() {
    return this.http.get<m.TokenApi[]>(`${BASE}/tokens-api`);
  }
  crearToken(nombre: string) {
    return this.http.post<m.TokenApi & { token: string }>(`${BASE}/tokens-api`, { nombre });
  }
  revocarToken(id: string) {
    return this.http.delete<void>(`${BASE}/tokens-api/${id}`);
  }

  // Clientes (la búsqueda va en el cuerpo: sin datos personales en URLs)
  buscarClientes(filtro: { texto?: string; activo?: boolean | null; page: number; pageSize: number }) {
    return this.http.post<m.Paginado<m.ClienteResumen>>(`${BASE}/clientes/buscar`, filtro);
  }
  cliente(id: string) {
    return this.http.get<m.ClienteDetalle>(`${BASE}/clientes/${id}`);
  }
  crearCliente(c: m.ClienteInput) {
    return this.http.post<m.Cliente>(`${BASE}/clientes`, c);
  }
  editarCliente(id: string, c: m.ClienteInput) {
    return this.http.put<m.Cliente>(`${BASE}/clientes/${id}`, c);
  }
  activarCliente(id: string, activo: boolean) {
    const accion = activo ? 'activar' : 'desactivar';
    return this.http.post<m.Cliente>(`${BASE}/clientes/${id}/${accion}`, null);
  }

  // Préstamos
  prestamos(f: m.FiltroPrestamos) {
    let params = new HttpParams().set('page', f.page).set('pageSize', f.pageSize);
    for (const estado of f.estado ?? []) params = params.append('estado', estado);
    if (f.modalidad) params = params.set('modalidad', f.modalidad);
    if (f.atrasado !== null && f.atrasado !== undefined)
      params = params.set('atrasado', f.atrasado);
    if (f.codigo) params = params.set('codigo', f.codigo);
    return this.http.get<m.Paginado<m.PrestamoResumen>>(`${BASE}/prestamos`, { params });
  }
  prestamo(id: string) {
    return this.http.get<m.PrestamoDetalle>(`${BASE}/prestamos/${id}`);
  }
  vistaPreviaPrestamo(c: m.CondicionesPrestamo) {
    return this.http.post<m.CronogramaPreview>(`${BASE}/prestamos/vista-previa`, c);
  }
  crearPrestamo(c: m.CondicionesPrestamo, clienteId: string) {
    return this.http.post<m.PrestamoDetalle>(`${BASE}/prestamos`, { ...c, clienteId });
  }
  anularPrestamo(id: string, motivo: string, version: string) {
    return this.http.post<m.PrestamoDetalle>(`${BASE}/prestamos/${id}/anular`, { motivo, version });
  }
  vistaPreviaPago(id: string, monto: number) {
    return this.http.post<m.PagoVistaPrevia>(`${BASE}/prestamos/${id}/pagos/vista-previa`, {
      monto,
    });
  }
  registrarPago(id: string, pago: m.PagoNuevo) {
    return this.http.post<{ pago: m.Pago; prestamo: m.PrestamoDetalle }>(
      `${BASE}/prestamos/${id}/pagos`,
      pago,
    );
  }
  anularPago(id: string, pagoId: string, motivo: string, version: string) {
    return this.http.post<m.PrestamoDetalle>(`${BASE}/prestamos/${id}/pagos/${pagoId}/anular`, {
      motivo,
      version,
    });
  }
  vistaPreviaProrroga(id: string, nuevaFechaVencimiento?: string) {
    return this.http.post<m.ProrrogaVistaPrevia>(`${BASE}/prestamos/${id}/prorroga/vista-previa`, {
      nuevaFechaVencimiento,
    });
  }
  prorrogar(id: string, datos: m.ProrrogaNueva) {
    return this.http.post<{ pago: m.Pago; prestamo: m.PrestamoDetalle }>(
      `${BASE}/prestamos/${id}/prorroga`,
      datos,
    );
  }
  vistaPreviaLiquidacion(id: string, fechaPago: string, calculoInteres: m.CalculoInteres) {
    return this.http.post<m.LiquidacionVistaPrevia>(`${BASE}/prestamos/${id}/liquidacion/vista-previa`, {
      fechaPago,
      calculoInteres,
    });
  }
  liquidar(id: string, datos: m.LiquidacionNueva) {
    return this.http.post<{ pago: m.Pago; prestamo: m.PrestamoDetalle }>(
      `${BASE}/prestamos/${id}/liquidacion`,
      datos,
    );
  }
  vistaPreviaRenovacion(id: string, nuevo: m.CondicionesPrestamo) {
    return this.http.post<m.RenovacionVistaPrevia>(
      `${BASE}/prestamos/${id}/renovacion/vista-previa`,
      { nuevo },
    );
  }
  renovar(id: string, idempotencyKey: string, version: string, nuevo: m.CondicionesPrestamo) {
    return this.http.post<{
      prestamoAnterior: m.PrestamoDetalle;
      prestamoNuevo: m.PrestamoDetalle;
    }>(`${BASE}/prestamos/${id}/renovacion`, { idempotencyKey, version, nuevo });
  }
  corregirFecha(
    id: string,
    cuotaId: string,
    datos: { nuevaFecha: string; motivo: string; version: string },
  ) {
    return this.http.put<m.PrestamoDetalle>(
      `${BASE}/prestamos/${id}/cuotas/${cuotaId}/fecha`,
      datos,
    );
  }
  recordatorio(id: string, cuotaId: string) {
    return this.http.post<m.Recordatorio>(
      `${BASE}/prestamos/${id}/cuotas/${cuotaId}/recordatorio`,
      null,
    );
  }

  // Contrato
  generarContrato(id: string) {
    return this.http.post<m.Contrato>(`${BASE}/prestamos/${id}/contrato/generar`, null);
  }
  contratoPdf(id: string) {
    return this.http.get(`${BASE}/prestamos/${id}/contrato/pdf`, { responseType: 'blob' });
  }
  subirFirmado(id: string, archivo: File) {
    const datos = new FormData();
    datos.append('archivo', archivo);
    return this.http.post<m.Contrato>(`${BASE}/prestamos/${id}/contrato/firmado`, datos);
  }
  contratoFirmado(id: string) {
    return this.http.get(`${BASE}/prestamos/${id}/contrato/firmado`, { responseType: 'blob' });
  }
}
