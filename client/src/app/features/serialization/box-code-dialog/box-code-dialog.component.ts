import { Component, inject } from '@angular/core';
import { MAT_DIALOG_DATA, MatDialogModule } from '@angular/material/dialog';
import { drawingSVG, gs1datamatrix } from '@bwip-js/browser';
import { Box } from '../serialization.model';

/** The square code that is printed on one box. */
@Component({
  selector: 'pt-box-code-dialog',
  imports: [MatDialogModule],
  template: `
    <h2 mat-dialog-title>Code of box {{ box.serial }}</h2>
    <mat-dialog-content>
      <img [src]="image" [alt]="'DataMatrix code of box ' + box.serial" />
      <p class="pt-code">{{ box.code }}</p>
      <p class="pt-quiet">01 is the GTIN, 17 the expiry date, 10 the batch and 21 the serial.</p>
    </mat-dialog-content>
    <mat-dialog-actions>
      <button type="button" class="pt-button" mat-dialog-close>Close</button>
    </mat-dialog-actions>
  `,
  styles: `
    mat-dialog-content {
      display: flex;
      flex-direction: column;
      gap: 16px;
    }

    img {
      align-self: center;
      inline-size: min(100%, 280px);
      border-radius: var(--pt-radius-control);
    }

    p {
      margin: 0;
      overflow-wrap: anywhere;
    }

    mat-dialog-actions {
      padding: 8px 24px 24px;
    }
  `,
})
export class BoxCodeDialogComponent {
  protected readonly box = inject<Box>(MAT_DIALOG_DATA);

  // Always black on white with an empty border, because many scanners need it.
  protected readonly image = `data:image/svg+xml,${encodeURIComponent(
    gs1datamatrix(
      { bcid: 'gs1datamatrix', text: this.box.code, padding: 4, backgroundcolor: 'FFFFFF' },
      drawingSVG(),
    ),
  )}`;
}
