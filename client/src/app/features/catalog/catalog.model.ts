export interface Product {
  id: string;
  gtin: string;
  name: string;
  boxesPerCarton: number;
  manufacturerId: string;
  manufacturerName: string | null;
  /** After the first batch the GTIN cannot change. */
  hasBatches: boolean;
}

export interface ProductDetails {
  gtin: string;
  name: string;
  /** How many boxes fit in one carton. */
  boxesPerCarton: number;
}

export type BatchStatus = 'Planned' | 'Active' | 'Cancelled';

export type BatchSort = 'ExpiryFirst' | 'ExpiryLast' | 'BatchNumber';

export interface BatchDetails {
  batchNumber: string;
  /** Only a date, such as 2028-12-31. */
  expiryDate: string;
  plannedQuantity: number;
}

export interface Batch extends BatchDetails {
  id: string;
  productId: string;
  status: BatchStatus;
}

/** One batch with the facts of its product. */
export interface BatchWithProduct extends Batch {
  productName: string;
  gtin: string;
  boxesPerCarton: number;
}

export interface ProductFilter {
  search: string;
  page: number;
  pageSize?: number;
  /** Only the products of this factory. */
  manufacturerId?: string;
}

export interface BatchFilter {
  productId: string;
  status: BatchStatus | '';
  sort: BatchSort;
  page: number;
}

export const maximumBatchQuantity = 100_000;

export const maximumBoxesPerCarton = 1_000;
