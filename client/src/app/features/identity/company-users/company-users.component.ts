import { Component, inject, input, signal } from '@angular/core';
import { NonNullableFormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatDialog } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { Action, messageFor } from '@shared/api/action';
import { confirm } from '@shared/confirm-dialog/confirm-dialog.component';
import { FocusFirstDirective } from '@shared/focus-first/focus-first.directive';
import { PagerComponent } from '@shared/pager/pager.component';
import { ProblemComponent } from '@shared/problem/problem.component';
import { Company, CompanyUser, TemporaryPassword } from '../identity.model';
import { IdentityService } from '../identity.service';
import { TemporaryPasswordDialogComponent } from '../temporary-password-dialog/temporary-password-dialog.component';

@Component({
  selector: 'pt-company-users',
  imports: [
    FocusFirstDirective,
    MatFormFieldModule,
    MatInputModule,
    PagerComponent,
    ProblemComponent,
    ReactiveFormsModule,
  ],
  templateUrl: './company-users.component.html',
  styleUrl: '../company-section.css',
})
export class CompanyUsersComponent {
  readonly company = input.required<Company>();

  private readonly identity = inject(IdentityService);
  private readonly dialog = inject(MatDialog);

  protected readonly messageFor = messageFor;
  protected readonly page = signal(1);
  protected readonly users = this.identity.readUsers(this.page, () => this.company().id);

  protected readonly adding = signal(false);
  protected readonly add = new Action();
  protected readonly change = new Action();
  protected readonly form = inject(NonNullableFormBuilder).group({
    email: ['', [Validators.required, Validators.email, Validators.maxLength(256)]],
  });

  protected async addUser(): Promise<void> {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }

    const added = await this.add.run(async () => {
      this.showPassword(
        await this.identity.addUser({ companyId: this.company().id, ...this.form.getRawValue() }),
      );
    });
    if (added) {
      this.closeForm();
      this.users.reload();
    }
  }

  protected async setActive(user: CompanyUser, isActive: boolean): Promise<void> {
    const agreed =
      isActive ||
      (await confirm(this.dialog, {
        title: `Deactivate ${user.email}?`,
        text: 'This user cannot sign in. If they are signed in now, they lose access in at most 15 minutes. You can activate the user again.',
        action: 'Deactivate user',
      }));
    if (agreed) {
      await this.changeUser(async () => {
        await this.identity.setUserActive(user.id, isActive);
      });
    }
  }

  protected async resetPassword(user: CompanyUser): Promise<void> {
    const agreed = await confirm(this.dialog, {
      title: `New password for ${user.email}?`,
      text: 'The old password stops working. You get a new temporary password to give to this user.',
      action: 'Create new password',
    });
    if (agreed) {
      await this.changeUser(async () => {
        this.showPassword(await this.identity.resetPassword(user.id));
      });
    }
  }

  protected closeForm(): void {
    this.form.reset();
    this.add.problem.set('');
    this.adding.set(false);
  }

  private async changeUser(work: () => Promise<void>): Promise<void> {
    if (await this.change.run(work)) {
      this.users.reload();
    }
  }

  /** The API never shows this password again, so a click outside must not close it. */
  private showPassword(data: TemporaryPassword): void {
    this.dialog.open(TemporaryPasswordDialogComponent, { data, disableClose: true });
  }
}
