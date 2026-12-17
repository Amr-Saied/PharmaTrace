import { Component, inject, linkedSignal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { MAT_DIALOG_DATA, MatDialogModule } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { RouterLink } from '@angular/router';
import { messageFor } from '@shared/api/action';
import { keepLast } from '@shared/api/keep-last';
import { PagerComponent } from '@shared/pager/pager.component';
import { ProblemComponent } from '@shared/problem/problem.component';
import { debounceTime, map } from 'rxjs';
import { CatalogService } from '../catalog.service';

export interface ProductsTableDialogData {
  factoryId: string;
  factoryName: string;
}

/** All products of one factory in a table, like a sheet in Excel. */
@Component({
  selector: 'pt-products-table-dialog',
  imports: [
    MatDialogModule,
    MatFormFieldModule,
    MatInputModule,
    PagerComponent,
    ProblemComponent,
    ReactiveFormsModule,
    RouterLink,
  ],
  templateUrl: './products-table-dialog.component.html',
  styleUrl: './products-table-dialog.component.css',
})
export class ProductsTableDialogComponent {
  protected readonly data = inject<ProductsTableDialogData>(MAT_DIALOG_DATA);

  protected readonly messageFor = messageFor;
  protected readonly searchField = new FormControl('', { nonNullable: true });
  private readonly search = toSignal(
    this.searchField.valueChanges.pipe(
      debounceTime(300),
      map((text) => text.trim()),
    ),
    { initialValue: '' },
  );
  // A new search starts on page 1.
  protected readonly page = linkedSignal({ source: this.search, computation: () => 1 });
  // 100 is the most that the API gives at once. Only a bigger factory needs a second page.
  protected readonly products = inject(CatalogService).readProducts(() => ({
    search: this.search(),
    manufacturerId: this.data.factoryId,
    page: this.page(),
    pageSize: 100,
  }));
  protected readonly list = keepLast(this.products);
}
