import { counted } from '@features/packing/packing.model';

export type ShipmentStatus =
  'Draft' | 'InTransit' | 'Cancelled' | 'Received' | 'ReceivedWithDifferences';

export type ShipmentDirection = 'Outgoing' | 'Incoming';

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
  arrivedPalletCount: number;
  arrivedCartonCount: number;
  /** When the destination finished. */
  receivedAt: string | null;
  /** It comes to the own company. */
  isIncoming: boolean;
}

export interface ShipmentUnit {
  id: string;
  sscc: string;
  isPallet: boolean;
  cartonCount: number;
  boxCount: number;
  arrivedAt: string | null;
  /** It arrived after the destination finished. */
  isLate: boolean;
}

/** A scanned unit that is not in the shipment. */
export interface ShipmentExtra {
  sscc: string;
  scannedAt: string;
}

export type ArrivalRefusal =
  'UnreadableCode' | 'NotInShipment' | 'OnPallet' | 'AlreadyArrived' | 'NothingExpected';

export interface ArrivalResult {
  accepted: boolean;
  isLate: boolean;
  refusal: ArrivalRefusal | null;
  message: string;
  sscc: string | null;
  shipment: Shipment;
}

export type NoticeType = 'OnTheWay' | 'Received' | 'ReceivedWithDifferences' | 'LateArrival';

export interface Notice {
  id: string;
  type: NoticeType;
  shipmentId: string;
  shipmentNumber: string;
  happenedAt: string;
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
  return countsText(palletCount, cartonCount) || 'nothing yet';
}

/** The units that did not arrive: "1 carton", or an empty text. */
export function missingText(shipment: Shipment): string {
  return countsText(
    shipment.palletCount - shipment.arrivedPalletCount,
    shipment.cartonCount - shipment.arrivedCartonCount,
  );
}

/** "9 cartons, 450 boxes" for a pallet, "50 boxes" for a carton. */
export function contentsText(unit: ShipmentUnit): string {
  const boxes = counted(unit.boxCount, 'box');
  return unit.isPallet ? `${counted(unit.cartonCount, 'carton')}, ${boxes}` : boxes;
}

function countsText(pallets: number, cartons: number): string {
  const parts = [
    pallets ? counted(pallets, 'pallet') : '',
    cartons ? counted(cartons, 'carton') : '',
  ];
  return parts.filter(Boolean).join(', ');
}
