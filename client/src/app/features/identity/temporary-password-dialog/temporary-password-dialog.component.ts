import { Component, inject, signal } from '@angular/core';
import { MAT_DIALOG_DATA, MatDialogModule } from '@angular/material/dialog';
import { TemporaryPassword } from '../identity.model';

@Component({
  selector: 'pt-temporary-password-dialog',
  imports: [MatDialogModule],
  template: `
    <h2 mat-dialog-title>Temporary password</h2>
    <mat-dialog-content>
      <p>Give it to {{ data.email }}. They must choose a new password when they sign in.</p>
      <p class="password pt-code">{{ data.temporaryPassword }}</p>
      <p><strong>You see it only now.</strong> If you lose it, create a new one.</p>
    </mat-dialog-content>
    <mat-dialog-actions class="pt-actions">
      <button type="button" class="pt-button" (click)="copy()">Copy password</button>
      <button type="button" class="pt-button" mat-dialog-close>I saved it</button>
      <span role="status">{{ copyResult() }}</span>
    </mat-dialog-actions>
  `,
  styles: `
    .password {
      color: var(--pt-text);
      font-size: 24px;
      overflow-wrap: anywhere;
    }

    mat-dialog-actions {
      padding: 8px 24px 24px;
    }
  `,
})
export class TemporaryPasswordDialogComponent {
  protected readonly data = inject<TemporaryPassword>(MAT_DIALOG_DATA);
  protected readonly copyResult = signal('');

  protected async copy(): Promise<void> {
    try {
      await navigator.clipboard.writeText(this.data.temporaryPassword);
      this.copyResult.set('Copied');
    } catch {
      this.copyResult.set('Not copied. Select the password and copy it yourself.');
    }
  }
}
