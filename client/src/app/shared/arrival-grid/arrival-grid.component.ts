import { Component, computed, input } from '@angular/core';

/** More tiles than this are too small to read. Then the numbers alone are clearer. */
const mostTiles = 24;

/** What was sent and what arrived, one tile for each pallet and carton. */
@Component({
  selector: 'pt-arrival-grid',
  template: `
    @if (tiles(); as rows) {
      <div>
        <p class="title">Sent by {{ sender() }}</p>
        <ul [attr.aria-label]="'Sent by ' + sender()">
          @for (tile of rows; track $index) {
            <li [class.pallet]="tile.isPallet">{{ tile.isPallet ? 'Pallet' : 'Carton' }}</li>
          }
        </ul>
      </div>
      <div>
        <p class="title">Arrived here</p>
        <ul aria-label="Arrived here">
          @for (tile of rows; track $index) {
            <li [class.pallet]="tile.isPallet" [class]="tile.arrived ? 'arrived' : 'missing'">
              {{ tile.arrived ? (tile.isPallet ? 'Pallet' : 'Carton') : 'Missing' }}
            </li>
          }
        </ul>
      </div>
    } @else {
      <p class="title">Pallets: {{ arrivedPallets() }} of {{ pallets() }} arrived</p>
      <p class="title">Cartons: {{ arrivedCartons() }} of {{ cartons() }} arrived</p>
    }
  `,
  styles: `
    :host {
      display: flex;
      flex-direction: column;
      gap: 20px;
    }

    .title {
      margin: 0 0 10px;
      font-weight: 600;
    }

    ul {
      display: grid;
      grid-template-columns: repeat(5, minmax(0, 1fr));
      align-items: end;
      gap: 6px;
      margin: 0;
      padding: 0;
      list-style: none;
    }

    li {
      display: grid;
      place-items: center;
      box-sizing: border-box;
      block-size: 56px;
      border: 2px solid var(--pt-text-quiet);
      border-radius: 6px;
      font-size: 16px;
      font-weight: 600;
    }

    .pallet {
      block-size: 88px;
    }

    .arrived {
      border-color: var(--pt-accent);
      background: var(--pt-accent);
      color: var(--pt-on-accent);
    }

    .missing {
      border: 2px dashed var(--pt-attention);
      color: var(--pt-attention);
    }

    @media (width < 700px) {
      li {
        font-size: 13px;
      }
    }
  `,
})
export class ArrivalGridComponent {
  readonly sender = input.required<string>();
  readonly pallets = input.required<number>();
  readonly cartons = input.required<number>();
  readonly arrivedPallets = input.required<number>();
  readonly arrivedCartons = input.required<number>();

  protected readonly tiles = computed(() => {
    if (this.pallets() + this.cartons() > mostTiles) {
      return null;
    }

    const row = (isPallet: boolean, count: number, arrived: number) =>
      Array.from({ length: count }, (_, index) => ({ isPallet, arrived: index < arrived }));
    return [
      ...row(true, this.pallets(), this.arrivedPallets()),
      ...row(false, this.cartons(), this.arrivedCartons()),
    ];
  });
}
