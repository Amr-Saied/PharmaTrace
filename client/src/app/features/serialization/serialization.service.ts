import { HttpClient, HttpResourceRef, httpResource } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Page } from '@shared/api/page.model';
import { firstValueFrom } from 'rxjs';
import { environment } from '../../../environments/environment';
import { Box, BoxFilter, Progress } from './serialization.model';

const apiUrl = `${environment.apiBaseUrl}/v1/batches`;

@Injectable({ providedIn: 'root' })
export class SerializationService {
  private readonly http = inject(HttpClient);

  /** Loads again when a signal inside the filter changes. Call it from a field. */
  readBoxes(filter: () => BoxFilter): HttpResourceRef<Page<Box> | undefined> {
    return httpResource(() => {
      const { batchId, ...params } = filter();
      return { url: `${apiUrl}/${batchId}/boxes`, params };
    });
  }

  readProgress(batchId: () => string): HttpResourceRef<Progress | undefined> {
    return httpResource(() => `${apiUrl}/${batchId()}/progress`);
  }

  /** Creates the serials of all boxes. The batch cannot change after this. */
  async startProduction(batchId: string): Promise<void> {
    await firstValueFrom(this.http.post(`${apiUrl}/${batchId}/start`, null));
  }
}
