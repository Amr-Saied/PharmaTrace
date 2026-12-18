import { Signal, linkedSignal } from '@angular/core';
import { messageFor } from '@shared/api/action';
import { ScanOutcome, ShownResult } from '@shared/scan-result/scan-result.component';

export interface LastScan {
  code: string;
  word: string;
  outcome: ScanOutcome;
  at: Date;
}

/** How many scans the "Last scans" list shows. They are kept only while the page is open. */
const lastScansShown = 8;

/** The scans of one work screen. Create it in a field. It starts empty again for the next id. */
export class ScanSession {
  readonly result;
  readonly lastScans;

  private readonly waiting: string[] = [];
  private scanning = false;

  /** `send` sends one code, then calls show() with the answer. */
  constructor(
    id: Signal<string>,
    private readonly send: (code: string) => Promise<void>,
  ) {
    this.result = linkedSignal<string, ShownResult | null>({
      source: id,
      computation: () => null,
    });
    this.lastScans = linkedSignal<string, LastScan[]>({ source: id, computation: () => [] });
  }

  /** A fast scanner can send the next code before the answer comes. Scans go one after another. */
  async scan(code: string): Promise<void> {
    this.waiting.push(code);
    if (this.scanning) {
      return;
    }

    this.scanning = true;
    for (let next = this.waiting.shift(); next; next = this.waiting.shift()) {
      try {
        await this.send(next);
      } catch (error) {
        this.show('attention', 'Not saved', messageFor(error), next);
      }
    }
    this.scanning = false;
  }

  show(outcome: ScanOutcome, word: string, text: string, code: string, listWord = word): void {
    this.result.set({ outcome, word, text });
    this.lastScans.update((scans) =>
      [{ code, word: listWord, outcome, at: new Date() }, ...scans].slice(0, lastScansShown),
    );
  }
}
