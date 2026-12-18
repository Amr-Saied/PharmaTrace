import { DecimalPipe } from '@angular/common';
import { Component, inject, input, linkedSignal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { MatDialog } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { messageFor } from '@shared/api/action';
import { keepLast, reloadWhenReady } from '@shared/api/keep-last';
import { PagerComponent } from '@shared/pager/pager.component';
import { ProblemComponent } from '@shared/problem/problem.component';
import { debounceTime, map } from 'rxjs';
import { BoxCodeDialogComponent } from '../box-code-dialog/box-code-dialog.component';
import { Box, BoxStatus } from '../serialization.model';
import { SerializationService } from '../serialization.service';

@Component({
  selector: 'pt-batch-boxes',
  imports: [
    DecimalPipe,
    MatFormFieldModule,
    MatInputModule,
    PagerComponent,
    ProblemComponent,
    ReactiveFormsModule,
  ],
  templateUrl: './batch-boxes.component.html',
  styleUrl: '../../catalog/catalog-page.css',
})
export class BatchBoxesComponent {
  readonly batchId = input.required<string>();

  private readonly dialog = inject(MatDialog);

  protected readonly messageFor = messageFor;
  protected readonly statusText: Record<BoxStatus, string> = {
    SerialReserved: 'Not printed yet',
    Commissioned: 'Good',
    Rejected: 'Bad',
    Packed: 'Packed',
  };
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
  protected readonly boxes = inject(SerializationService).readBoxes(() => ({
    batchId: this.batchId(),
    serial: this.search(),
    page: this.page(),
  }));
  protected readonly list = keepLast(this.boxes);

  /** The line changed some boxes. */
  readonly reload = reloadWhenReady(this.boxes);

  protected showCode(box: Box): void {
    this.dialog.open(BoxCodeDialogComponent, { data: box, width: '480px', maxWidth: '95vw' });
  }
}
