import { Component, computed, inject, linkedSignal, signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { Router, RouterLink } from '@angular/router';
import { AuthService } from '@core/auth/auth.service';
import { Action, messageFor } from '@shared/api/action';
import { PagerComponent } from '@shared/pager/pager.component';
import { ProblemComponent } from '@shared/problem/problem.component';
import { debounceTime, map } from 'rxjs';
import { ProductDetails } from '../catalog.model';
import { CatalogService } from '../catalog.service';
import { ProductFormComponent } from '../product-form.component';

@Component({
  selector: 'pt-products-page',
  imports: [
    MatFormFieldModule,
    MatInputModule,
    PagerComponent,
    ProblemComponent,
    ProductFormComponent,
    ReactiveFormsModule,
    RouterLink,
  ],
  templateUrl: './products-page.component.html',
  styleUrl: '../catalog-page.css',
})
export class ProductsPageComponent {
  private readonly catalog = inject(CatalogService);
  private readonly router = inject(Router);
  private readonly user = inject(AuthService).user;

  protected readonly messageFor = messageFor;
  protected readonly canChange = computed(() => this.user()?.role === 'FactoryOperator');

  protected readonly searchField = new FormControl('', { nonNullable: true });
  protected readonly search = toSignal(
    this.searchField.valueChanges.pipe(
      debounceTime(300),
      map((text) => text.trim()),
    ),
    { initialValue: '' },
  );
  // A new search starts on page 1.
  protected readonly page = linkedSignal({ source: this.search, computation: () => 1 });
  protected readonly products = this.catalog.readProducts(() => ({
    search: this.search(),
    page: this.page(),
  }));

  protected readonly adding = signal(false);
  protected readonly add = new Action();

  protected async addProduct(details: ProductDetails): Promise<void> {
    await this.add.run(async () => {
      const product = await this.catalog.addProduct(details);
      await this.router.navigate(['/products', product.id]);
    });
  }

  protected closeForm(): void {
    this.add.problem.set('');
    this.adding.set(false);
  }
}
