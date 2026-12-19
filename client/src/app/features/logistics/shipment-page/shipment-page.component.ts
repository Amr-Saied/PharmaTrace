import { DatePipe } from '@angular/common';
import { Component, effect, inject, input, linkedSignal, viewChild } from '@angular/core';
import { MatDialog } from '@angular/material/dialog';
import { RouterLink } from '@angular/router';
import { ssccGroups } from '@features/packing/packing.model';
import { Action, messageFor } from '@shared/api/action';
import { keepLast, reloadWhenReady } from '@shared/api/keep-last';
import { confirm } from '@shared/confirm-dialog/confirm-dialog.component';
import { LastScansComponent } from '@shared/last-scans/last-scans.component';
import { PagerComponent } from '@shared/pager/pager.component';
import { ProblemComponent } from '@shared/problem/problem.component';
import { ScanFieldComponent } from '@shared/scan-field/scan-field.component';
import { ScanResultComponent } from '@shared/scan-result/scan-result.component';
import { ScanSession } from '@shared/scan-session';
import { ShipmentExtrasComponent } from '../shipment-extras/shipment-extras.component';
import {
  Shipment,
  ShipmentUnit,
  contentsText,
  loadText,
  missingText,
  placeText,
  shipmentRefusalWords,
} from '../shipment.model';
import { ShipmentService } from '../shipment.service';

/** Loads a shipment with scans, then sends it. */
@Component({
  selector: 'pt-shipment-page',
  imports: [
    DatePipe,
    LastScansComponent,
    PagerComponent,
    ProblemComponent,
    RouterLink,
    ScanFieldComponent,
    ScanResultComponent,
    ShipmentExtrasComponent,
  ],
  templateUrl: './shipment-page.component.html',
  styleUrl: '../../packing/work-page.css',
})
export class ShipmentPageComponent {
  /** From the address: /shipments/:id */
  readonly id = input.required<string>();

  private readonly service = inject(ShipmentService);
  private readonly dialog = inject(MatDialog);
  private readonly scanField = viewChild(ScanFieldComponent);

  protected readonly messageFor = messageFor;
  protected readonly ssccGroups = ssccGroups;
  protected readonly contentsText = contentsText;
  protected readonly loadText = loadText;
  protected readonly missingText = missingText;
  protected readonly placeText = placeText;
  protected readonly loaded = this.service.readShipment(this.id);

  /** The newest shipment: from the last answer, or from the first load. */
  protected readonly shipment = linkedSignal<Shipment | undefined>(() =>
    this.loaded.hasValue() ? this.loaded.value() : undefined,
  );

  protected readonly page = linkedSignal({ source: this.id, computation: () => 1 });
  protected readonly contents = this.service.readUnits(this.id, this.page);
  protected readonly units = keepLast(this.contents);
  private readonly reloadUnits = reloadWhenReady(this.contents);

  protected readonly titles = {
    Draft: 'Load shipment',
    InTransit: 'On the way:',
    Cancelled: 'Cancelled:',
    Received: 'Arrived:',
    ReceivedWithDifferences: 'Arrived with differences:',
  };
  protected readonly waitingTexts = {
    Draft: 'Waiting for a scan. Scan a closed pallet or carton.',
    InTransit: 'This shipment has left. It cannot change any more.',
    Cancelled: 'This shipment was cancelled. Its pallets and cartons are free again.',
    Received: 'Everything arrived.',
    ReceivedWithDifferences: 'The destination wrote down the differences.',
  };

  protected readonly change = new Action();
  protected readonly scans = new ScanSession(this.id, async (code) => {
    const answer = await this.service.scan(this.id(), code);
    this.shipment.set(answer.shipment);
    const shown = answer.sscc ? ssccGroups(answer.sscc) : code;
    if (answer.accepted) {
      this.scans.show('accepted', 'Accepted', answer.message, shown, 'Loaded');
      this.reloadUnits();
    } else {
      const word = answer.refusal ? shipmentRefusalWords[answer.refusal] : 'Refused';
      this.scans.show('refused', 'Refused', answer.message, shown, word);
    }
  });

  constructor() {
    // The cursor waits in the scan field as soon as it is on the screen.
    effect(() => this.scanField()?.focus());
  }

  protected async remove(unit: ShipmentUnit): Promise<void> {
    await this.change.run(async () => {
      this.shipment.set(await this.service.removeUnit(this.id(), unit.id));
      const sscc = ssccGroups(unit.sscc);
      const word = unit.isPallet ? 'Pallet' : 'Carton';
      this.scans.show('attention', 'Removed', `${word} ${sscc} is off the shipment.`, sscc);
      if (this.page() > 1 && this.units()?.items.length === 1) {
        this.page.update((page) => page - 1);
      } else {
        this.reloadUnits();
      }
    });
    this.scanField()?.focus();
  }

  protected async send(shipment: Shipment): Promise<void> {
    const agreed = await confirm(this.dialog, {
      title: `Send ${shipment.number}?`,
      text: `${loadText(shipment)} to ${placeText(shipment.to)}. After sending, it cannot change or be cancelled.`,
      action: `Send ${loadText(shipment)}`,
      keep: 'Keep loading',
    });
    if (agreed) {
      await this.change.run(async () => {
        this.shipment.set(await this.service.send(shipment.id));
        this.scans.result.set({
          outcome: 'accepted',
          word: 'Sent',
          text: `${shipment.number} is on the way to ${placeText(shipment.to)}.`,
        });
      });
    }
    this.scanField()?.focus();
  }

  protected async cancel(shipment: Shipment): Promise<void> {
    const agreed = await confirm(this.dialog, {
      title: `Cancel ${shipment.number}?`,
      text: 'Its pallets and cartons stay here and are free for another shipment.',
      action: 'Cancel this shipment',
      keep: 'Keep loading',
    });
    if (agreed) {
      await this.change.run(async () => {
        this.shipment.set(await this.service.cancel(shipment.id));
        this.scans.result.set(null);
      });
    }
    this.scanField()?.focus();
  }
}
