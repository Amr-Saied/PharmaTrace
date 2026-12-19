export type UnitStatus = 'Open' | 'Closed' | 'InTransit' | 'Received';

export interface Carton {
  id: string;
  /** 18 digits. Show it with ssccGroups(). */
  sscc: string;
  status: UnitStatus;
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
  /** The pallet that has the carton. */
  palletId: string | null;
  /** The shipment that holds it now. */
  shipmentId: string | null;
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

/** 1 → "1 box", 2 → "2 boxes". */
export function counted(count: number, word: 'box' | 'carton' | 'pallet'): string {
  return `${count} ${word}${count === 1 ? '' : word === 'box' ? 'es' : 's'}`;
}

export interface Pallet {
  id: string;
  sscc: string;
  status: UnitStatus;
  locationId: string;
  locationName: string;
  cartonCount: number;
  openedAt: string;
  closedAt: string | null;
  shipmentId: string | null;
}

export type PalletScanRefusal =
  | 'UnreadableCode'
  | 'UnknownCarton'
  | 'NotACarton'
  | 'CartonOpen'
  | 'AlreadyOnThisPallet'
  | 'OnAnotherPallet'
  | 'InShipment'
  | 'OtherPlace'
  | 'PalletNotOpen';

export interface PalletScanResult {
  accepted: boolean;
  refusal: PalletScanRefusal | null;
  message: string;
  sscc: string | null;
  pallet: Pallet;
}

export const palletRefusalWords: Record<PalletScanRefusal, string> = {
  UnreadableCode: 'Not a carton code',
  UnknownCarton: 'Unknown carton',
  NotACarton: 'This is a pallet',
  CartonOpen: 'Carton is open',
  AlreadyOnThisPallet: 'Already on this pallet',
  OnAnotherPallet: 'On another pallet',
  InShipment: 'In a shipment',
  OtherPlace: 'From another place',
  PalletNotOpen: 'Pallet is closed',
};

export interface UnitFilter {
  locationId: string;
  status: UnitStatus;
  page: number;
}
