import { DatePipe } from '@angular/common';
import { Component, input } from '@angular/core';
import { LastScan } from '@shared/scan-session';

/** The newest scans of a work screen, with a short word and the time. */
@Component({
  selector: 'pt-last-scans',
  imports: [DatePipe],
  template: `
    @if (scans().length) {
      <h2 class="pt-section-title">Last scans</h2>
      <ul>
        @for (scan of scans(); track scan) {
          <li>
            <span class="pt-code code">{{ scan.code }}</span>
            <span [class]="scan.outcome">{{ scan.word }}</span>
            <span class="pt-code time">{{ scan.at | date: 'HH:mm:ss' }}</span>
          </li>
        }
      </ul>
    }
  `,
  styles: `
    ul {
      margin: 12px 0 0;
      padding: 0;
      list-style: none;
    }

    li {
      display: grid;
      grid-template-columns: fit-content(50%) 1fr auto;
      gap: 8px 24px;
      padding-block: 12px;
      border-block-end: 1px solid var(--pt-line);
    }

    .code {
      min-inline-size: 14ch;
      overflow-wrap: anywhere;
    }

    .accepted {
      color: var(--pt-ok);
    }

    .refused {
      color: var(--pt-refused);
    }

    .attention {
      color: var(--pt-attention);
    }

    .time {
      color: var(--pt-text-quiet);
    }

    @media (width < 700px) {
      li {
        grid-template-columns: minmax(0, 1fr) minmax(0, 1fr);
      }

      .code {
        min-inline-size: 0;
      }

      .time {
        grid-column: 1;
      }
    }
  `,
})
export class LastScansComponent {
  readonly scans = input.required<LastScan[]>();
}
