import { HttpClient, HttpResourceRef, httpResource } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Page } from '@shared/api/page.model';
import { firstValueFrom } from 'rxjs';
import { environment } from '../../../environments/environment';
import { Carton, Pallet, PalletScanResult, ScanResult } from './packing.model';

const apiUrl = `${environment.apiBaseUrl}/v1/cartons`;
const palletsUrl = `${environment.apiBaseUrl}/v1/pallets`;
const locationKey = 'pt.packing.location';

type Read<T> = HttpResourceRef<T | undefined>;

/** The "read" methods load again when a signal inside them changes. Call them from a field. */
@Injectable({ providedIn: 'root' })
export class PackingService {
  private readonly http = inject(HttpClient);

  /** Nothing is loaded while the location is empty. */
  readOpenCartons(locationId: () => string): Read<Page<Carton>> {
    return httpResource(() =>
      locationId()
        ? { url: apiUrl, params: { status: 'Open', locationId: locationId(), pageSize: 50 } }
        : undefined,
    );
  }

  readCarton(id: () => string): Read<Carton> {
    return httpResource(() => `${apiUrl}/${id()}`);
  }

  openCarton(locationId: string): Promise<Carton> {
    return firstValueFrom(this.http.post<Carton>(apiUrl, { locationId }));
  }

  /** A refused box is a normal answer with accepted: false, not an error. */
  scan(cartonId: string, code: string): Promise<ScanResult> {
    return firstValueFrom(this.http.post<ScanResult>(`${apiUrl}/${cartonId}/scans`, { code }));
  }

  removeBox(cartonId: string, serial: string): Promise<Carton> {
    return firstValueFrom(
      this.http.delete<Carton>(`${apiUrl}/${cartonId}/boxes/${encodeURIComponent(serial)}`),
    );
  }

  close(cartonId: string): Promise<Carton> {
    return firstValueFrom(this.http.post<Carton>(`${apiUrl}/${cartonId}/close`, null));
  }

  readOpenPallets(locationId: () => string): Read<Page<Pallet>> {
    return httpResource(() =>
      locationId()
        ? { url: palletsUrl, params: { status: 'Open', locationId: locationId(), pageSize: 50 } }
        : undefined,
    );
  }

  readPallet(id: () => string): Read<Pallet> {
    return httpResource(() => `${palletsUrl}/${id()}`);
  }

  readCartonsOnPallet(palletId: () => string, page: () => number): Read<Page<Carton>> {
    return httpResource(() => ({ url: apiUrl, params: { palletId: palletId(), page: page() } }));
  }

  openPallet(locationId: string): Promise<Pallet> {
    return firstValueFrom(this.http.post<Pallet>(palletsUrl, { locationId }));
  }

  scanCarton(palletId: string, code: string): Promise<PalletScanResult> {
    return firstValueFrom(
      this.http.post<PalletScanResult>(`${palletsUrl}/${palletId}/scans`, { code }),
    );
  }

  removeCarton(palletId: string, cartonId: string): Promise<Pallet> {
    return firstValueFrom(
      this.http.delete<Pallet>(`${palletsUrl}/${palletId}/cartons/${cartonId}`),
    );
  }

  closePallet(palletId: string): Promise<Pallet> {
    return firstValueFrom(this.http.post<Pallet>(`${palletsUrl}/${palletId}/close`, null));
  }

  /** The operator picks the packing place once. This browser remembers it. */
  get savedLocation(): string {
    return localStorage.getItem(locationKey) ?? '';
  }

  set savedLocation(id: string) {
    localStorage.setItem(locationKey, id);
  }
}
