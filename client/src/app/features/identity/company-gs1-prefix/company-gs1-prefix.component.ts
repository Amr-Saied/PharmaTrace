import { Component, inject, input, output, signal } from '@angular/core';
import { NonNullableFormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { Action } from '@shared/api/action';
import { FocusFirstDirective } from '@shared/focus-first/focus-first.directive';
import { ProblemComponent } from '@shared/problem/problem.component';
import { Company } from '../identity.model';
import { IdentityService } from '../identity.service';

/** The GS1 number of a factory. Without it, the factory cannot pack cartons. */
@Component({
  selector: 'pt-company-gs1-prefix',
  imports: [
    FocusFirstDirective,
    MatFormFieldModule,
    MatInputModule,
    ProblemComponent,
    ReactiveFormsModule,
  ],
  template: `
    <div class="pt-actions top">
      <div>
        <h2 class="pt-section-title">GS1 company prefix</h2>
        @if (company().gs1Prefix; as prefix) {
          <p class="pt-code">{{ prefix }}</p>
        } @else {
          <p class="pt-quiet">Not set yet. The factory cannot pack cartons without it.</p>
        }
      </div>
      @if (!editing()) {
        <button type="button" class="pt-button" (click)="open()">
          {{ company().gs1Prefix ? 'Change prefix' : 'Set prefix' }}
        </button>
      }
    </div>

    @if (editing()) {
      <form class="pt-form" [formGroup]="form" (ngSubmit)="save()">
        <mat-form-field appearance="outline">
          <mat-label>GS1 company prefix</mat-label>
          <input
            matInput
            ptFocusFirst
            formControlName="gs1Prefix"
            inputmode="numeric"
            maxlength="10"
            autocomplete="off"
          />
          <mat-hint>7 to 10 digits. Carton codes start with it</mat-hint>
          <mat-error>A GS1 prefix has 7 to 10 digits</mat-error>
        </mat-form-field>

        <pt-problem [text]="change.problem()" />
        <div class="pt-actions">
          <button type="submit" class="pt-button-main" [attr.aria-disabled]="change.sending()">
            Save prefix
          </button>
          <button type="button" class="pt-button" (click)="editing.set(false)">Cancel</button>
        </div>
      </form>
    }
  `,
  styles: `
    :host {
      display: flex;
      flex-direction: column;
      gap: 16px;
    }

    .top {
      justify-content: space-between;
    }
  `,
})
export class CompanyGs1PrefixComponent {
  readonly company = input.required<Company>();
  readonly changed = output<Company>();

  private readonly identity = inject(IdentityService);

  protected readonly editing = signal(false);
  protected readonly change = new Action();
  protected readonly form = inject(NonNullableFormBuilder).group({
    gs1Prefix: ['', [Validators.required, Validators.pattern(/^\d{7,10}$/)]],
  });

  protected open(): void {
    this.form.reset({ gs1Prefix: this.company().gs1Prefix ?? '' });
    this.change.problem.set('');
    this.editing.set(true);
  }

  protected async save(): Promise<void> {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }

    await this.change.run(async () => {
      const saved = await this.identity.setGs1Prefix(
        this.company().id,
        this.form.getRawValue().gs1Prefix,
      );
      this.changed.emit(saved);
      this.editing.set(false);
    });
  }
}
