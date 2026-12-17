import { Component, computed, inject, input, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { AuthService } from '@core/auth/auth.service';
import { Action, messageFor } from '@shared/api/action';
import { ProblemComponent } from '@shared/problem/problem.component';
import { ProductDetails } from '../catalog.model';
import { CatalogService } from '../catalog.service';
import { ProductBatchesComponent } from '../product-batches/product-batches.component';
import { ProductFormComponent } from '../product-form.component';

@Component({
  selector: 'pt-product-page',
  imports: [ProblemComponent, ProductBatchesComponent, ProductFormComponent, RouterLink],
  templateUrl: './product-page.component.html',
  styleUrl: '../catalog-page.css',
})
export class ProductPageComponent {
  /** From the address: /products/:id */
  readonly id = input.required<string>();

  private readonly catalog = inject(CatalogService);
  private readonly user = inject(AuthService).user;

  protected readonly messageFor = messageFor;
  protected readonly canChange = computed(() => this.user()?.role === 'FactoryOperator');
  protected readonly product = this.catalog.readProduct(this.id);
  protected readonly editing = signal(false);
  protected readonly change = new Action();

  protected async save(details: ProductDetails): Promise<void> {
    const saved = await this.change.run(async () => {
      this.product.set(await this.catalog.changeProduct(this.id(), details));
    });
    if (saved) {
      this.editing.set(false);
    }
  }

  protected closeForm(): void {
    this.change.problem.set('');
    this.editing.set(false);
  }

  /** After the first batch the GTIN is fixed, and the form must know it. */
  protected batchAdded(): void {
    this.product.update((product) => product && { ...product, hasBatches: true });
  }
}
