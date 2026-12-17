export type BoxStatus = 'SerialReserved';

export interface Box {
  id: number;
  serial: string;
  status: BoxStatus;
  /** The text inside the DataMatrix: (01)GTIN(17)expiry(10)batch(21)serial. */
  code: string;
}

export interface BoxFilter {
  batchId: string;
  /** The first characters of a serial, or all of them. */
  serial: string;
  page: number;
}
