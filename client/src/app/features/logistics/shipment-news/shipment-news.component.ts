import { DatePipe } from '@angular/common';
import { Component, inject } from '@angular/core';
import { RouterLink } from '@angular/router';
import { Notice, NoticeType } from '../shipment.model';
import { ShipmentService } from '../shipment.service';

const texts: Record<NoticeType, string> = {
  OnTheWay: 'is on the way to you',
  Received: 'arrived complete',
  ReceivedWithDifferences: 'arrived with something missing',
  LateArrival: 'has a late arrival',
};

/** The last news about shipments. Without news it shows nothing. */
@Component({
  selector: 'pt-shipment-news',
  imports: [DatePipe, RouterLink],
  template: `
    @if (notices.hasValue() && notices.value().items.length) {
      <h2 class="pt-section-title">News</h2>
      <ul class="pt-list">
        @for (notice of notices.value().items; track notice.id) {
          <li>
            <span>
              <a [routerLink]="[pathOf(notice), notice.shipmentId]">{{ notice.shipmentNumber }}</a>
              {{ texts[notice.type] }}
            </span>
            <span class="pt-quiet">{{ notice.happenedAt | date: 'd MMM, HH:mm' }}</span>
          </li>
        }
      </ul>
    }
  `,
  styles: `
    :host {
      display: flex;
      flex-direction: column;
      gap: 12px;
    }

    a {
      display: inline-flex;
      align-items: center;
      min-block-size: 44px;
      color: var(--pt-accent);
      font-weight: 600;
    }
  `,
})
export class ShipmentNewsComponent {
  protected readonly texts = texts;
  protected readonly notices = inject(ShipmentService).readNotices(5);

  protected pathOf(notice: Notice): string {
    return notice.type === 'OnTheWay' ? '/receiving' : '/shipments';
  }
}
