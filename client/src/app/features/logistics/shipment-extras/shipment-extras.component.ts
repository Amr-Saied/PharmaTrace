import { DatePipe } from '@angular/common';
import { Component, effect, inject, input, linkedSignal } from '@angular/core';
import { ssccGroups } from '@features/packing/packing.model';
import { keepLast, reloadWhenReady } from '@shared/api/keep-last';
import { PagerComponent } from '@shared/pager/pager.component';
import { ShipmentService } from '../shipment.service';

/** The units that came with the truck but are not in the shipment. Without any it shows nothing. */
@Component({
  selector: 'pt-shipment-extras',
  imports: [DatePipe, PagerComponent],
  template: `
    @if (extras(); as list) {
      @if (list.items.length) {
        <h2 class="pt-section-title">Not in this shipment, put aside</h2>
        <ul class="pt-list">
          @for (extra of list.items; track extra.sscc) {
            <li>
              <span class="pt-code">{{ ssccGroups(extra.sscc) }}</span>
              <span class="pt-quiet">{{ extra.scannedAt | date: 'd MMM, HH:mm' }}</span>
            </li>
          }
        </ul>
        <pt-pager
          label="Pages of units that are not in this shipment"
          [total]="list.total"
          [pageSize]="list.pageSize"
          [(page)]="page"
        />
      }
    }
  `,
  styles: `
    :host {
      display: flex;
      flex-direction: column;
      gap: 12px;
    }
  `,
})
export class ShipmentExtrasComponent {
  readonly shipmentId = input.required<string>();

  /** The list loads again when this number changes. */
  readonly version = input(0);

  protected readonly ssccGroups = ssccGroups;
  protected readonly page = linkedSignal({ source: this.shipmentId, computation: () => 1 });
  private readonly loaded = inject(ShipmentService).readExtras(this.shipmentId, this.page);
  protected readonly extras = keepLast(this.loaded);
  private readonly reload = reloadWhenReady(this.loaded);

  constructor() {
    effect(() => {
      if (this.version() > 0) {
        this.reload();
      }
    });
  }
}
