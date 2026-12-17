import { Component, inject, input, signal } from '@angular/core';
import { MatDialog } from '@angular/material/dialog';
import { RouterLink } from '@angular/router';
import { messageFor } from '@shared/api/action';
import { keepLast } from '@shared/api/keep-last';
import { PagerComponent } from '@shared/pager/pager.component';
import { ProblemComponent } from '@shared/problem/problem.component';
import { CatalogService } from '../catalog.service';
import {
  ProductsTableDialogComponent,
  ProductsTableDialogData,
} from '../products-table-dialog/products-table-dialog.component';

/** A short list of the products of one factory, for the company page of the Admin. */
@Component({
  selector: 'pt-company-products',
  imports: [PagerComponent, ProblemComponent, RouterLink],
  templateUrl: './company-products.component.html',
  styleUrl: './company-products.component.css',
})
export class CompanyProductsComponent {
  readonly factoryId = input.required<string>();
  readonly factoryName = input.required<string>();

  private readonly dialog = inject(MatDialog);

  protected readonly messageFor = messageFor;
  protected readonly page = signal(1);
  protected readonly products = inject(CatalogService).readProducts(() => ({
    search: '',
    manufacturerId: this.factoryId(),
    page: this.page(),
    pageSize: 5,
  }));
  protected readonly list = keepLast(this.products);

  protected showAll(): void {
    const data: ProductsTableDialogData = {
      factoryId: this.factoryId(),
      factoryName: this.factoryName(),
    };
    this.dialog.open(ProductsTableDialogComponent, {
      data,
      width: '1000px',
      maxWidth: '95vw',
    });
  }
}
