import { counted } from '@features/packing/packing.model';

export type ShipmentStatus = 'Draft' | 'InTransit' | 'Cancelled';

export interface Place {
  companyName: string;
  locationName: string;
}

export interface Shipment {
  id: string;
  /** For people, for example SH-1042. */
  number: string;
  status: ShipmentStatus;
  fromLocationId: string;
  from: Place;
  to: Place;
  palletCount: number;
  /** Only loose cartons, not the ones on a pallet. */
  cartonCount: number;
  createdAt: string;
  shippedAt: string | null;
  cancelledAt: string | null;
}

export interface ShipmentUnit {
  id: string;
  sscc: string;
  isPallet: boolean;
  cartonCount: number;
  boxCount: number;
}

export interface Destination extends Place {
  locationId: string;
  gln: string;
}

export type ShipmentScanRefusal =
  | 'UnreadableCode'
  | 'UnknownUnit'
  | 'UnitOpen'
  | 'OnPallet'
  | 'AlreadyInThisShipment'
  | 'InAnotherShipment'
  | 'InTransit'
  | 'OtherPlace'
  | 'Expired'
  | 'ShipmentNotDraft';

export interface ShipmentScanResult {
  accepted: boolean;
  refusal: ShipmentScanRefusal | null;
  message: string;
  sscc: string | null;
  shipment: Shipment;
}

/** The short words of the "Last scans" list. */
export const shipmentRefusalWords: Record<ShipmentScanRefusal, string> = {
  UnreadableCode: 'Cannot read the code',
  UnknownUnit: 'Unknown code',
  UnitOpen: 'Still open',
  OnPallet: 'On a pallet',
  AlreadyInThisShipment: 'Already on this shipment',
  InAnotherShipment: 'On another shipment',
  InTransit: 'Has left already',
  OtherPlace: 'From another place',
  Expired: 'Expired',
  ShipmentNotDraft: 'Shipment is closed',
};

export function placeText(place: Place): string {
  return `${place.companyName}, ${place.locationName}`;
}

/** "2 pallets, 1 carton", or "nothing yet". */
export function loadText({ palletCount, cartonCount }: Shipment): string {
  const parts = [
    palletCount ? counted(palletCount, 'pallet') : '',
    cartonCount ? counted(cartonCount, 'carton') : '',
  ];
  return parts.filter(Boolean).join(', ') || 'nothing yet';
}
