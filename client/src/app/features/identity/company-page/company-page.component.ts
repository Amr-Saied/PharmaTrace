import { Component, inject, input } from '@angular/core';
import { MatDialog } from '@angular/material/dialog';
import { RouterLink } from '@angular/router';
import { CompanyProductsComponent } from '@features/catalog/company-products/company-products.component';
import { Action, messageFor } from '@shared/api/action';
import { confirm } from '@shared/confirm-dialog/confirm-dialog.component';
import { ProblemComponent } from '@shared/problem/problem.component';
import { CompanyGs1PrefixComponent } from '../company-gs1-prefix/company-gs1-prefix.component';
import { CompanyLocationsComponent } from '../company-locations/company-locations.component';
import { CompanyUsersComponent } from '../company-users/company-users.component';
import { Company } from '../identity.model';
import { IdentityService } from '../identity.service';

@Component({
  selector: 'pt-company-page',
  imports: [
    CompanyGs1PrefixComponent,
    CompanyLocationsComponent,
    CompanyProductsComponent,
    CompanyUsersComponent,
    ProblemComponent,
    RouterLink,
  ],
  templateUrl: './company-page.component.html',
  styleUrl: './company-page.component.css',
})
export class CompanyPageComponent {
  /** From the address: /companies/:id */
  readonly id = input.required<string>();

  private readonly identity = inject(IdentityService);
  private readonly dialog = inject(MatDialog);

  protected readonly messageFor = messageFor;
  protected readonly company = this.identity.readCompany(this.id);
  protected readonly change = new Action();

  protected async setActive(company: Company, isActive: boolean): Promise<void> {
    const agreed =
      isActive ||
      (await confirm(this.dialog, {
        title: `Deactivate ${company.name}?`,
        text: 'Nobody from this company can sign in. Users who are signed in now lose access in at most 15 minutes. You can activate the company again.',
        action: 'Deactivate company',
      }));
    if (agreed) {
      await this.change.run(async () => {
        this.company.set(await this.identity.setCompanyActive(company.id, isActive));
      });
    }
  }
}
