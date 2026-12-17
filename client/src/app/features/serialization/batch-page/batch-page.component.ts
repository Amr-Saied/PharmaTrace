import { DatePipe, DecimalPipe, formatNumber } from '@angular/common';
import { Component, LOCALE_ID, computed, inject, input } from '@angular/core';
import { MatDialog } from '@angular/material/dialog';
import { RouterLink } from '@angular/router';
import { AuthService } from '@core/auth/auth.service';
import { BatchWithProduct } from '@features/catalog/catalog.model';
import { CatalogService } from '@features/catalog/catalog.service';
import { Action, messageFor } from '@shared/api/action';
import { confirm } from '@shared/confirm-dialog/confirm-dialog.component';
import { ProblemComponent } from '@shared/problem/problem.component';
import { BatchBoxesComponent } from '../batch-boxes/batch-boxes.component';
import { BatchProgressComponent } from '../batch-progress/batch-progress.component';
import { SerializationService } from '../serialization.service';

@Component({
  selector: 'pt-batch-page',
  imports: [
    BatchBoxesComponent,
    BatchProgressComponent,
    DatePipe,
    DecimalPipe,
    ProblemComponent,
    RouterLink,
  ],
  templateUrl: './batch-page.component.html',
  styleUrl: '../../catalog/catalog-page.css',
})
export class BatchPageComponent {
  /** From the address: /batches/:id */
  readonly id = input.required<string>();

  private readonly serialization = inject(SerializationService);
  private readonly dialog = inject(MatDialog);
  private readonly locale = inject(LOCALE_ID);
  private readonly user = inject(AuthService).user;

  protected readonly messageFor = messageFor;
  protected readonly canStart = computed(() => this.user()?.role === 'FactoryOperator');
  protected readonly batch = inject(CatalogService).readBatch(this.id);
  protected readonly start = new Action();

  protected async startProduction(batch: BatchWithProduct): Promise<void> {
    const count = formatNumber(batch.plannedQuantity, this.locale);
    const agreed = await confirm(this.dialog, {
      title: `Start batch ${batch.batchNumber}?`,
      text: `This creates ${count} serial ${batch.plannedQuantity === 1 ? 'number' : 'numbers'}. After that, you cannot change or cancel the batch.`,
      action: 'Start production',
      keep: 'Not now',
    });
    if (agreed && (await this.start.run(() => this.serialization.startProduction(batch.id)))) {
      this.batch.reload();
    }
  }
}
