import { Component, inject } from '@angular/core';
import { MAT_DIALOG_DATA, MatDialog, MatDialogModule } from '@angular/material/dialog';
import { firstValueFrom } from 'rxjs';

export interface ConfirmDialogData {
  title: string;
  text: string;
  /** What the button does, such as "Deactivate user". */
  action: string;
  /** The other button. Use it when "Cancel" is not clear. */
  keep?: string;
}

@Component({
  selector: 'pt-confirm-dialog',
  imports: [MatDialogModule],
  template: `
    <h2 mat-dialog-title>{{ data.title }}</h2>
    <mat-dialog-content>{{ data.text }}</mat-dialog-content>
    <mat-dialog-actions class="pt-actions">
      <button type="button" class="pt-button" [mat-dialog-close]="false">
        {{ data.keep ?? 'Cancel' }}
      </button>
      <button type="button" class="pt-button" [mat-dialog-close]="true">{{ data.action }}</button>
    </mat-dialog-actions>
  `,
  styles: `
    mat-dialog-actions {
      padding: 8px 24px 24px;
    }
  `,
})
export class ConfirmDialogComponent {
  protected readonly data = inject<ConfirmDialogData>(MAT_DIALOG_DATA);
}

/** Returns true only when the user clicks the action. */
export async function confirm(dialog: MatDialog, data: ConfirmDialogData): Promise<boolean> {
  const opened = dialog.open<ConfirmDialogComponent, ConfirmDialogData, boolean>(
    ConfirmDialogComponent,
    { data },
  );
  return (await firstValueFrom(opened.afterClosed())) ?? false;
}
