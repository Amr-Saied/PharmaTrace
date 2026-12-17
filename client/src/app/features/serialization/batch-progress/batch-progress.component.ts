import { DecimalPipe } from '@angular/common';
import { Component, DestroyRef, computed, inject, input, output } from '@angular/core';
import { messageFor } from '@shared/api/action';
import { keepLast, reloadWhenReady } from '@shared/api/keep-last';
import { ProblemComponent } from '@shared/problem/problem.component';
import { ProductionLiveService } from '../production-live.service';
import { SerializationService } from '../serialization.service';

/** How many boxes are good, bad and waiting. The numbers follow the production line. */
@Component({
  selector: 'pt-batch-progress',
  imports: [DecimalPipe, ProblemComponent],
  templateUrl: './batch-progress.component.html',
  styleUrl: './batch-progress.component.css',
})
export class BatchProgressComponent {
  readonly batchId = input.required<string>();
  readonly changed = output();

  protected readonly messageFor = messageFor;
  protected readonly progress = inject(SerializationService).readProgress(this.batchId);
  protected readonly numbers = keepLast(this.progress);
  protected readonly checked = computed(() => {
    const numbers = this.numbers();
    return numbers ? numbers.good + numbers.bad : 0;
  });

  private readonly reload = reloadWhenReady(this.progress);
  protected readonly live = inject(ProductionLiveService).watch(this.batchId, () => {
    this.reload();
    this.changed.emit();
  });

  constructor() {
    inject(DestroyRef).onDestroy(() => this.live.stop());
  }
}
