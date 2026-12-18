import { DatePipe } from '@angular/common';
import { Component, effect, inject, input, linkedSignal, viewChild } from '@angular/core';
import { MatDialog } from '@angular/material/dialog';
import { Router, RouterLink } from '@angular/router';
import { Action, messageFor } from '@shared/api/action';
import { keepLast, reloadWhenReady } from '@shared/api/keep-last';
import { confirm } from '@shared/confirm-dialog/confirm-dialog.component';
import { LastScansComponent } from '@shared/last-scans/last-scans.component';
import { PagerComponent } from '@shared/pager/pager.component';
import { ProblemComponent } from '@shared/problem/problem.component';
import { ScanFieldComponent } from '@shared/scan-field/scan-field.component';
import { ScanResultComponent } from '@shared/scan-result/scan-result.component';
import { ScanSession } from '@shared/scan-session';
import { Carton, Pallet, counted, palletRefusalWords, ssccGroups } from '../packing.model';
import { PackingService } from '../packing.service';

@Component({
  selector: 'pt-pallet-page',
  imports: [
    DatePipe,
    LastScansComponent,
    PagerComponent,
    ProblemComponent,
    RouterLink,
    ScanFieldComponent,
    ScanResultComponent,
  ],
  templateUrl: './pallet-page.component.html',
  styleUrl: '../work-page.css',
})
export class PalletPageComponent {
  /** From the address: /packing/pallets/:id */
  readonly id = input.required<string>();

  private readonly packing = inject(PackingService);
  private readonly dialog = inject(MatDialog);
  private readonly router = inject(Router);
  private readonly scanField = viewChild(ScanFieldComponent);

  protected readonly messageFor = messageFor;
  protected readonly ssccGroups = ssccGroups;
  protected readonly counted = counted;
  protected readonly loaded = this.packing.readPallet(this.id);

  /** The newest pallet: from the last answer, or from the first load. */
  protected readonly pallet = linkedSignal<Pallet | undefined>(() =>
    this.loaded.hasValue() ? this.loaded.value() : undefined,
  );

  protected readonly page = linkedSignal({ source: this.id, computation: () => 1 });
  protected readonly contents = this.packing.readCartonsOnPallet(this.id, this.page);
  protected readonly cartons = keepLast(this.contents);
  private readonly reloadCartons = reloadWhenReady(this.contents);

  protected readonly change = new Action();
  protected readonly scans = new ScanSession(this.id, async (code) => {
    const answer = await this.packing.scanCarton(this.id(), code);
    this.pallet.set(answer.pallet);
    const shown = answer.sscc ? ssccGroups(answer.sscc) : code;
    if (answer.accepted) {
      this.scans.show('accepted', 'Accepted', answer.message, shown, 'Added');
      this.reloadCartons();
    } else {
      const word = answer.refusal ? palletRefusalWords[answer.refusal] : 'Refused';
      this.scans.show('refused', 'Refused', answer.message, shown, word);
    }
  });

  constructor() {
    // The cursor waits in the scan field as soon as it is on the screen.
    effect(() => this.scanField()?.focus());
  }

  protected async remove(carton: Carton): Promise<void> {
    await this.change.run(async () => {
      this.pallet.set(await this.packing.removeCarton(this.id(), carton.id));
      const sscc = ssccGroups(carton.sscc);
      this.scans.show('attention', 'Removed', `Carton ${sscc} is off the pallet.`, sscc);
      if (this.page() > 1 && this.cartons()?.items.length === 1) {
        this.page.update((page) => page - 1);
      } else {
        this.reloadCartons();
      }
    });
    this.scanField()?.focus();
  }

  protected async close(pallet: Pallet): Promise<void> {
    const cartons = counted(pallet.cartonCount, 'carton');
    const agreed = await confirm(this.dialog, {
      title: 'Close this pallet?',
      text: `It has ${cartons}. After closing, no carton can go on or off.`,
      action: `Close pallet with ${cartons}`,
      keep: 'Keep packing',
    });

    if (agreed) {
      await this.change.run(async () => {
        const closed = await this.packing.closePallet(pallet.id);
        this.pallet.set(closed);
        this.scans.result.set({
          outcome: 'accepted',
          word: 'Closed',
          text: `The pallet is closed with ${counted(closed.cartonCount, 'carton')}.`,
        });
      });
    }
    this.scanField()?.focus();
  }

  protected async openNext(pallet: Pallet): Promise<void> {
    await this.change.run(async () => {
      const next = await this.packing.openPallet(pallet.locationId);
      await this.router.navigate(['/packing/pallets', next.id]);
    });
  }
}
