import { Component, ElementRef, input, output, viewChild } from '@angular/core';

/**
 * The large field for a USB scanner. A scanner types the code and presses Enter. The field
 * empties itself at once, so the next scan can come while the last one is still sending.
 */
@Component({
  selector: 'pt-scan-field',
  template: `
    <label class="pt-section-title" [for]="id">{{ label() }}</label>
    <input
      #field
      [id]="id"
      class="field"
      type="text"
      autocomplete="off"
      autocapitalize="characters"
      spellcheck="false"
      [placeholder]="placeholder()"
      [disabled]="disabled()"
      (keydown.enter)="send(field)"
    />
  `,
  styles: `
    :host {
      display: flex;
      flex-direction: column;
      gap: 12px;
    }

    .field {
      box-sizing: border-box;
      inline-size: 100%;
      block-size: 76px;
      padding-inline: 24px;
      border: 2px solid var(--pt-accent);
      border-radius: var(--pt-radius-control);
      background: var(--pt-surface);
      color: var(--pt-text);
      font: 400 26px var(--pt-font-code);
    }

    .field::placeholder {
      color: var(--pt-text-quiet);
    }

    .field:disabled {
      border-color: var(--pt-line);
    }

    @media (width < 700px) {
      .field {
        font-size: 20px;
        padding-inline: 16px;
      }
    }
  `,
})
export class ScanFieldComponent {
  readonly label = input('Scan the next box');
  readonly placeholder = input('Scan or type a serial');
  readonly disabled = input(false);
  readonly scanned = output<string>();

  private static nextId = 0;
  protected readonly id = `pt-scan-${ScanFieldComponent.nextId++}`;
  private readonly field = viewChild.required<ElementRef<HTMLInputElement>>('field');

  /** After every scan and every button, the cursor comes back here. */
  focus(): void {
    this.field().nativeElement.focus();
  }

  protected send(field: HTMLInputElement): void {
    const code = field.value.trim();
    field.value = '';
    if (code) {
      this.scanned.emit(code);
    }
  }
}
