import { HttpClient, HttpResourceRef, httpResource } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Page } from '@shared/api/page.model';
import { firstValueFrom } from 'rxjs';
import { environment } from '../../../environments/environment';
import {
  Destination,
  Shipment,
  ShipmentScanResult,
  ShipmentStatus,
  ShipmentUnit,
} from './shipment.model';

const apiUrl = `${environment.apiBaseUrl}/v1/shipments`;

type Read<T> = HttpResourceRef<T | undefined>;

/** The "read" methods load again when a signal inside them changes. Call them from a field. */
@Injectable({ providedIn: 'root' })
export class ShipmentService {
  private readonly http = inject(HttpClient);

  readShipments(filter: () => { status: ShipmentStatus; page: number }): Read<Page<Shipment>> {
    return httpResource(() => ({ url: apiUrl, params: filter() }));
  }

  /** Only the places where the own company may send. */
  readDestinations(filter: () => { search: string; page: number }): Read<Page<Destination>> {
    return httpResource(() => ({ url: `${apiUrl}/destinations`, params: filter() }));
  }

  readShipment(id: () => string): Read<Shipment> {
    return httpResource(() => `${apiUrl}/${id()}`);
  }

  readUnits(id: () => string, page: () => number): Read<Page<ShipmentUnit>> {
    return httpResource(() => ({ url: `${apiUrl}/${id()}/units`, params: { page: page() } }));
  }

  create(fromLocationId: string, toLocationId: string): Promise<Shipment> {
    return firstValueFrom(this.http.post<Shipment>(apiUrl, { fromLocationId, toLocationId }));
  }

  /** A refused unit is a normal answer with accepted: false, not an error. */
  scan(id: string, code: string): Promise<ShipmentScanResult> {
    return firstValueFrom(this.http.post<ShipmentScanResult>(`${apiUrl}/${id}/scans`, { code }));
  }

  removeUnit(id: string, unitId: string): Promise<Shipment> {
    return firstValueFrom(this.http.delete<Shipment>(`${apiUrl}/${id}/units/${unitId}`));
  }

  send(id: string): Promise<Shipment> {
    return firstValueFrom(this.http.post<Shipment>(`${apiUrl}/${id}/ship`, null));
  }

  cancel(id: string): Promise<Shipment> {
    return firstValueFrom(this.http.post<Shipment>(`${apiUrl}/${id}/cancel`, null));
  }
}
