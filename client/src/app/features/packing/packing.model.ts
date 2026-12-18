export type CartonStatus = 'Open' | 'Closed';

export interface Carton {
  id: string;
  /** 18 digits. Show it with ssccGroups(). */
  sscc: string;
  status: CartonStatus;
  locationId: string;
  locationName: string;
  /** Null until the first box is in. The first box decides the batch and the size. */
  batchId: string | null;
  productName: string | null;
  batchNumber: string | null;
  expiryDate: string | null;
  boxCount: number;
  capacity: number | null;
  openedAt: string;
  closedAt: string | null;
}

export type ScanRefusal =
  | 'UnreadableCode'
  | 'UnknownBox'
  | 'NotChecked'
  | 'Bad'
  | 'AlreadyInThisCarton'
  | 'InAnotherCarton'
  | 'OtherBatch'
  | 'CartonFull'
  | 'CartonNotOpen';

export interface ScanResult {
  accepted: boolean;
  refusal: ScanRefusal | null;
  /** What happened and what to do next, for the big result panel. */
  message: string;
  serial: string | null;
  carton: Carton;
}

/** The short words of the "Last scans" list. */
export const refusalWords: Record<ScanRefusal, string> = {
  UnreadableCode: 'Cannot read the code',
  UnknownBox: 'Unknown box',
  NotChecked: 'Not checked yet',
  Bad: 'Bad box',
  AlreadyInThisCarton: 'Already in this carton',
  InAnotherCarton: 'In another carton',
  OtherBatch: 'Other batch',
  CartonFull: 'Carton is full',
  CartonNotOpen: 'Carton is closed',
};

/** 395060000000000412 → "395060 000000 000412", as the design asks. */
export function ssccGroups(sscc: string): string {
  return sscc.match(/.{1,6}/g)?.join(' ') ?? sscc;
}
