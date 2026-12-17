import { Component, inject, input, signal } from '@angular/core';
import { NonNullableFormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { Action, messageFor } from '@shared/api/action';
import { FocusFirstDirective } from '@shared/focus-first/focus-first.directive';
import { PagerComponent } from '@shared/pager/pager.component';
import { ProblemComponent } from '@shared/problem/problem.component';
import { Company } from '../identity.model';
import { IdentityService } from '../identity.service';

@Component({
  selector: 'pt-company-locations',
  imports: [
    FocusFirstDirective,
    MatFormFieldModule,
    MatInputModule,
    PagerComponent,
    ProblemComponent,
    ReactiveFormsModule,
  ],
  templateUrl: './company-locations.component.html',
  styleUrl: '../company-section.css',
})
export class CompanyLocationsComponent {
  readonly company = input.required<Company>();

  private readonly identity = inject(IdentityService);

  protected readonly messageFor = messageFor;
  protected readonly page = signal(1);
  protected readonly locations = this.identity.readLocations(this.page, () => this.company().id);

  protected readonly adding = signal(false);
  protected readonly add = new Action();
  protected readonly form = inject(NonNullableFormBuilder).group({
    name: ['', [Validators.required, Validators.maxLength(200)]],
    gln: ['', [Validators.required, Validators.pattern(/^\d{13}$/)]],
  });

  protected async addLocation(): Promise<void> {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }

    const added = await this.add.run(async () => {
      await this.identity.addLocation({
        companyId: this.company().id,
        ...this.form.getRawValue(),
      });
    });
    if (added) {
      this.closeForm();
      this.locations.reload();
    }
  }

  protected closeForm(): void {
    this.form.reset();
    this.add.problem.set('');
    this.adding.set(false);
  }
}
