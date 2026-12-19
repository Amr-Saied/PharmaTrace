import { DatePipe } from '@angular/common';
import { Component, effect, inject, input, linkedSignal, signal, viewChild } from '@angular/core';
import { MatDialog } from '@angular/material/dialog';
import { RouterLink } from '@angular/router';
import { ssccGroups } from '@features/packing/packing.model';
import { Action, messageFor } from '@shared/api/action';
import { keepLast, reloadWhenReady } from '@shared/api/keep-last';
import { ArrivalGridComponent } from '@shared/arrival-grid/arrival-grid.component';
import { confirm } from '@shared/confirm-dialog/confirm-dialog.component';
import { PagerComponent } from '@shared/pager/pager.component';
import { ProblemComponent } from '@shared/problem/problem.component';
import { ScanFieldComponent } from '@shared/scan-field/scan-field.component';
import { ScanResultComponent } from '@shared/scan-result/scan-result.component';
import { ScanSession } from '@shared/scan-session';
import { ShipmentExtrasComponent } from '../shipment-extras/shipment-extras.component';
import { Shipment, contentsText, missingText, placeText } from '../shipment.model';
import { ShipmentService } from '../shipment.service';

/** The destination scans what arrived, then finishes the shipment. */
@Component({
  selector: 'pt-receive-page',
  imports: [
    ArrivalGridComponent,
    DatePipe,
    PagerComponent,
    ProblemComponent,
    RouterLink,
    ScanFieldComponent,
    ScanResultComponent,
    ShipmentExtrasComponent,
  ],
  templateUrl: './receive-page.component.html',
  styleUrls: ['../../packing/work-page.css', './receive-page.component.css'],
})
export class ReceivePageComponent {
  /** From the address: /receiving/:id */
  readonly id = input.required<string>();

  private readonly service = inject(ShipmentService);
  private readonly dialog = inject(MatDialog);
  private readonly scanField = viewChild(ScanFieldComponent);

  protected readonly messageFor = messageFor;
  protected readonly ssccGroups = ssccGroups;
  protected readonly contentsText = contentsText;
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
  protected readonly extrasVersion = signal(0);

  /** One key for this shipment. If the answer gets lost, the next try sends the same key. */
  private readonly receiveKey = linkedSignal({
    source: this.id,
    computation: () => crypto.randomUUID(),
  });

  protected readonly change = new Action();
  protected readonly scans = new ScanSession(this.id, async (code) => {
    const answer = await this.service.arrive(this.id(), code);
    this.shipment.set(answer.shipment);
    const shown = answer.sscc ? ssccGroups(answer.sscc) : code;
    if (answer.accepted) {
      this.scans.show(
        'accepted',
        answer.isLate ? 'Late arrival' : 'Arrived',
        answer.message,
        shown,
      );
      this.reloadUnits();
    } else {
      this.scans.show('refused', 'Refused', answer.message, shown);
      if (answer.refusal === 'NotInShipment') {
        this.extrasVersion.update((version) => version + 1);
      }
    }
  });

  constructor() {
    // The cursor waits in the scan field as soon as it is on the screen.
    effect(() => this.scanField()?.focus());
  }

  protected arrived(shipment: Shipment): number {
    return shipment.arrivedPalletCount + shipment.arrivedCartonCount;
  }

  protected async finish(shipment: Shipment): Promise<void> {
    const missing = missingText(shipment);
    const agreed =
      !missing ||
      (await confirm(this.dialog, {
        title: `Finish ${shipment.number}?`,
        text: `Missing: ${missing}. It is marked for investigation. If it comes later, scan it here as a late arrival.`,
        action: `Finish with ${missing} missing`,
        keep: 'Keep scanning',
      }));
    if (agreed) {
      await this.change.run(async () => {
        const received = await this.service.receive(shipment.id, this.receiveKey());
        this.shipment.set(received);
        const stillMissing = missingText(received);
        this.scans.result.set({
          outcome: stillMissing ? 'attention' : 'accepted',
          word: 'Finished',
          text: stillMissing
            ? `${received.number} is received. Missing: ${stillMissing}.`
            : `${received.number} is received. Everything arrived.`,
        });
      });
    }
    this.scanField()?.focus();
  }
}
