import { HttpClient, HttpResourceRef, httpResource } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Page } from '@shared/api/page.model';
import { firstValueFrom } from 'rxjs';
import { environment } from '../../../environments/environment';
import { Batch, BatchDetails, BatchFilter, Product, ProductDetails } from './catalog.model';

const apiUrl = `${environment.apiBaseUrl}/v1`;

type Read<T> = HttpResourceRef<T | undefined>;

/** The "read" methods load again when a signal inside them changes. Call them from a field. */
@Injectable({ providedIn: 'root' })
export class CatalogService {
  private readonly http = inject(HttpClient);

  readProducts(search: () => string, page: () => number): Read<Page<Product>> {
    return httpResource(() => ({
      url: `${apiUrl}/products`,
      params: { search: search(), page: page() },
    }));
  }

  readProduct(id: () => string): Read<Product> {
    return httpResource(() => `${apiUrl}/products/${id()}`);
  }

  readBatches(filter: () => BatchFilter): Read<Page<Batch>> {
    return httpResource(() => {
      const { status, ...others } = filter();
      return { url: `${apiUrl}/batches`, params: { ...others, ...(status && { status }) } };
    });
  }

  addProduct(product: ProductDetails): Promise<Product> {
    return firstValueFrom(this.http.post<Product>(`${apiUrl}/products`, product));
  }

  changeProduct(id: string, product: ProductDetails): Promise<Product> {
    return firstValueFrom(this.http.put<Product>(`${apiUrl}/products/${id}`, product));
  }

  addBatch(productId: string, batch: BatchDetails): Promise<Batch> {
    return firstValueFrom(this.http.post<Batch>(`${apiUrl}/batches`, { productId, ...batch }));
  }

  changeBatch(id: string, batch: BatchDetails): Promise<Batch> {
    return firstValueFrom(this.http.put<Batch>(`${apiUrl}/batches/${id}`, batch));
  }

  cancelBatch(id: string): Promise<Batch> {
    return firstValueFrom(this.http.post<Batch>(`${apiUrl}/batches/${id}/cancel`, null));
  }
}
