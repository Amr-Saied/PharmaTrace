import { DatePipe } from '@angular/common';
import { Component, computed, effect, inject, input, linkedSignal, viewChild } from '@angular/core';
import { MatDialog } from '@angular/material/dialog';
import { Router, RouterLink } from '@angular/router';
import { Action, messageFor } from '@shared/api/action';
import { CartonGridComponent } from '@shared/carton-grid/carton-grid.component';
import { confirm } from '@shared/confirm-dialog/confirm-dialog.component';
import { ProblemComponent } from '@shared/problem/problem.component';
import { ScanFieldComponent } from '@shared/scan-field/scan-field.component';
import {
  ScanOutcome,
  ScanResultComponent,
  ShownResult,
} from '@shared/scan-result/scan-result.component';
import { Carton, refusalWords, ssccGroups } from '../packing.model';
import { PackingService } from '../packing.service';

interface LastScan {
  code: string;
  word: string;
  outcome: ScanOutcome;
  at: Date;
}

/** How many scans the "Last scans" list shows. They are kept only while the page is open. */
const lastScansShown = 8;

@Component({
  selector: 'pt-carton-page',
  imports: [
    CartonGridComponent,
    DatePipe,
    ProblemComponent,
    RouterLink,
    ScanFieldComponent,
    ScanResultComponent,
  ],
  templateUrl: './carton-page.component.html',
  styleUrl: './carton-page.component.css',
})
export class CartonPageComponent {
  /** From the address: /packing/cartons/:id */
  readonly id = input.required<string>();

  private readonly packing = inject(PackingService);
  private readonly dialog = inject(MatDialog);
  private readonly router = inject(Router);
  private readonly scanField = viewChild(ScanFieldComponent);

  protected readonly messageFor = messageFor;
  protected readonly ssccGroups = ssccGroups;
  protected readonly loaded = this.packing.readCarton(this.id);

  /** The newest carton: from the last answer, or from the first load. */
  protected readonly carton = linkedSignal<Carton | undefined>(() =>
    this.loaded.hasValue() ? this.loaded.value() : undefined,
  );

  // These start empty again when the address changes to the next carton.
  protected readonly result = linkedSignal<string, ShownResult | null>({
    source: this.id,
    computation: () => null,
  });
  protected readonly lastScans = linkedSignal<string, LastScan[]>({
    source: this.id,
    computation: () => [],
  });

  /** The serials this page put in, newest last. "Remove the last box" takes them back one by one. */
  private readonly added = linkedSignal<string, string[]>({
    source: this.id,
    computation: () => [],
  });
  protected readonly lastAdded = computed(() => this.added().at(-1));

  protected readonly change = new Action();
  private readonly waitingScans: string[] = [];
  private scanning = false;

  constructor() {
    // The cursor waits in the scan field as soon as it is on the screen.
    effect(() => this.scanField()?.focus());
  }

  /** A fast scanner can send the next code before the answer comes. Scans go one after another. */
  protected async scan(code: string): Promise<void> {
    this.waitingScans.push(code);
    if (this.scanning) {
      return;
    }

    this.scanning = true;
    try {
      for (let next = this.waitingScans.shift(); next; next = this.waitingScans.shift()) {
        await this.scanOne(next);
      }
    } finally {
      this.scanning = false;
    }
  }

  protected async removeLastBox(): Promise<void> {
    const serial = this.lastAdded();
    if (!serial) {
      return;
    }

    await this.change.run(async () => {
      this.carton.set(await this.packing.removeBox(this.id(), serial));
      this.added.update((serials) => serials.slice(0, -1));
      this.show(
        'attention',
        'Removed',
        `Box ${serial} is out of the carton. Put it aside.`,
        serial,
      );
    });
    this.scanField()?.focus();
  }

  protected async close(carton: Carton): Promise<void> {
    const full = carton.boxCount === carton.capacity;
    const agreed =
      full ||
      (await confirm(this.dialog, {
        title: 'Close this carton?',
        text: `It has ${carton.boxCount} of ${carton.capacity} boxes. After closing, no box can go in or out.`,
        action: `Close carton with ${carton.boxCount} ${carton.boxCount === 1 ? 'box' : 'boxes'}`,
        keep: 'Keep packing',
      }));

    if (agreed) {
      await this.change.run(async () => {
        const closed = await this.packing.close(carton.id);
        this.carton.set(closed);
        const boxes = `${closed.boxCount} ${closed.boxCount === 1 ? 'box' : 'boxes'}`;
        this.result.set({
          outcome: 'accepted',
          word: 'Closed',
          text: `The carton is closed with ${boxes}.`,
        });
      });
    }
    this.scanField()?.focus();
  }

  protected async openNext(carton: Carton): Promise<void> {
    let next: Carton | undefined;
    if (
      await this.change.run(
        async () => void (next = await this.packing.openCarton(carton.locationId)),
      )
    ) {
      await this.router.navigate(['/packing/cartons', next!.id]);
    }
  }

  private async scanOne(code: string): Promise<void> {
    try {
      const answer = await this.packing.scan(this.id(), code);
      this.carton.set(answer.carton);
      const shown = answer.serial ?? code;
      if (answer.accepted) {
        this.added.update((serials) => [...serials, shown]);
        this.show('accepted', 'Accepted', answer.message, shown, 'Added');
      } else {
        const word = answer.refusal ? refusalWords[answer.refusal] : 'Refused';
        this.show('refused', 'Refused', answer.message, shown, word);
      }
    } catch (error) {
      this.show('attention', 'Not saved', messageFor(error), code);
    }
  }

  private show(
    outcome: ScanOutcome,
    word: string,
    text: string,
    code: string,
    listWord = word,
  ): void {
    this.result.set({ outcome, word, text });
    this.lastScans.update((scans) =>
      [{ code, word: listWord, outcome, at: new Date() }, ...scans].slice(0, lastScansShown),
    );
  }
}
