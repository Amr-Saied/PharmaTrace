import { Component, inject, linkedSignal, signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { NonNullableFormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { Router, RouterLink } from '@angular/router';
import { Action, messageFor } from '@shared/api/action';
import { FocusFirstDirective } from '@shared/focus-first/focus-first.directive';
import { PagerComponent } from '@shared/pager/pager.component';
import { ProblemComponent } from '@shared/problem/problem.component';
import { debounceTime, map } from 'rxjs';
import { CompanyType, companyTypes } from '../identity.model';
import { IdentityService } from '../identity.service';

@Component({
  selector: 'pt-companies-page',
  imports: [
    FocusFirstDirective,
    MatFormFieldModule,
    MatInputModule,
    PagerComponent,
    ProblemComponent,
    ReactiveFormsModule,
    RouterLink,
  ],
  templateUrl: './companies-page.component.html',
  styleUrl: './companies-page.component.css',
})
export class CompaniesPageComponent {
  private readonly identity = inject(IdentityService);
  private readonly router = inject(Router);
  private readonly forms = inject(NonNullableFormBuilder);

  protected readonly types = companyTypes;
  protected readonly messageFor = messageFor;

  protected readonly searchField = this.forms.control('');
  protected readonly search = toSignal(
    this.searchField.valueChanges.pipe(
      debounceTime(300),
      map((text) => text.trim()),
    ),
    { initialValue: '' },
  );
  // A new search starts on page 1.
  protected readonly page = linkedSignal({ source: this.search, computation: () => 1 });
  protected readonly companies = this.identity.readCompanies(this.search, this.page);

  protected readonly adding = signal(false);
  protected readonly add = new Action();
  protected readonly form = this.forms.group({
    name: ['', [Validators.required, Validators.maxLength(200)]],
    type: this.forms.control<CompanyType>('Factory'),
  });

  protected async addCompany(): Promise<void> {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }

    await this.add.run(async () => {
      const company = await this.identity.addCompany(this.form.getRawValue());
      await this.router.navigate(['/companies', company.id]);
    });
  }

  protected closeForm(): void {
    this.form.reset();
    this.add.problem.set('');
    this.adding.set(false);
  }
}
