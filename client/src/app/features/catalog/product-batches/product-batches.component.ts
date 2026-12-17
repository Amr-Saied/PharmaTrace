import { DatePipe, DecimalPipe } from '@angular/common';
import { Component, inject, input, linkedSignal, output, signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import {
  FormControl,
  NonNullableFormBuilder,
  ReactiveFormsModule,
  Validators,
} from '@angular/forms';
import { MatDialog } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { RouterLink } from '@angular/router';
import { Action, messageFor } from '@shared/api/action';
import { confirm } from '@shared/confirm-dialog/confirm-dialog.component';
import { FocusFirstDirective } from '@shared/focus-first/focus-first.directive';
import { PagerComponent } from '@shared/pager/pager.component';
import { ProblemComponent } from '@shared/problem/problem.component';
import { Batch, BatchSort, BatchStatus, maximumBatchQuantity } from '../catalog.model';
import { CatalogService } from '../catalog.service';

@Component({
  selector: 'pt-product-batches',
  imports: [
    DatePipe,
    DecimalPipe,
    FocusFirstDirective,
    MatFormFieldModule,
    MatInputModule,
    PagerComponent,
    ProblemComponent,
    ReactiveFormsModule,
    RouterLink,
  ],
  templateUrl: './product-batches.component.html',
  styleUrl: './product-batches.component.css',
})
export class ProductBatchesComponent {
  readonly productId = input.required<string>();
  readonly canChange = input.required<boolean>();
  readonly added = output();

  private readonly catalog = inject(CatalogService);
  private readonly dialog = inject(MatDialog);

  protected readonly messageFor = messageFor;
  protected readonly maximum = maximumBatchQuantity;

  protected readonly statusField = new FormControl<BatchStatus | ''>('', { nonNullable: true });
  protected readonly sortField = new FormControl<BatchSort>('ExpiryFirst', { nonNullable: true });
  protected readonly status = toSignal(this.statusField.valueChanges, { initialValue: '' });
  private readonly sort = toSignal(this.sortField.valueChanges, { initialValue: 'ExpiryFirst' });
  // Another filter or sort order starts on page 1.
  protected readonly page = linkedSignal({
    source: () => [this.status(), this.sort()],
    computation: () => 1,
  });
  protected readonly batches = this.catalog.readBatches(() => ({
    productId: this.productId(),
    status: this.status(),
    sort: this.sort(),
    page: this.page(),
  }));

  /** The batch in the form: a saved one, "new", or null when the form is closed. */
  protected readonly editing = signal<Batch | 'new' | null>(null);
  protected readonly save = new Action();
  protected readonly cancel = new Action();
  protected readonly form = inject(NonNullableFormBuilder).group({
    batchNumber: ['', [Validators.required, Validators.pattern(/^[A-Za-z0-9\-_/.]{1,20}$/)]],
    expiryDate: ['', Validators.required],
    plannedQuantity: [
      1000,
      [
        Validators.required,
        Validators.min(1),
        Validators.max(maximumBatchQuantity),
        Validators.pattern(/^\d+$/),
      ],
    ],
  });

  protected openForm(batch: Batch | 'new'): void {
    this.form.reset(
      batch === 'new'
        ? undefined
        : {
            batchNumber: batch.batchNumber,
            expiryDate: batch.expiryDate,
            plannedQuantity: batch.plannedQuantity,
          },
    );
    this.save.problem.set('');
    this.editing.set(batch);
  }

  protected async saveBatch(): Promise<void> {
    const batch = this.editing();
    if (this.form.invalid || batch === null) {
      this.form.markAllAsTouched();
      return;
    }

    const saved = await this.save.run(async () => {
      const details = this.form.getRawValue();
      if (batch === 'new') {
        await this.catalog.addBatch(this.productId(), details);
        this.added.emit();
      } else {
        await this.catalog.changeBatch(batch.id, details);
      }
    });
    if (saved) {
      this.editing.set(null);
      this.batches.reload();
    }
  }

  protected async cancelBatch(batch: Batch): Promise<void> {
    const agreed = await confirm(this.dialog, {
      title: `Cancel batch ${batch.batchNumber}?`,
      text: 'You cannot undo this. The batch stays in the list, and its number cannot be used again.',
      action: 'Cancel this batch',
      keep: 'Keep the batch',
    });
    if (
      agreed &&
      (await this.cancel.run(async () => {
        await this.catalog.cancelBatch(batch.id);
      }))
    ) {
      this.editing.set(null);
      this.batches.reload();
    }
  }
}
