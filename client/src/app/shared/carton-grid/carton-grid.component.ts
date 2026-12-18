import { Component, computed, input } from '@angular/core';

/**
 * One place for every box of a carton: full places in the accent color, the newest box white.
 * A very large carton shows a bar instead, because small squares would be too many to read.
 */
@Component({
  selector: 'pt-carton-grid',
  template: `
    @if (places().length) {
      <ol class="grid" aria-hidden="true">
        @for (place of places(); track $index) {
          <li [class]="place"></li>
        }
      </ol>
    } @else {
      <div class="bar" aria-hidden="true">
        <div [style.inline-size.%]="percent()"></div>
      </div>
    }
  `,
  styles: `
    .grid {
      display: grid;
      grid-template-columns: repeat(10, 1fr);
      /* Small squares also when the panel is as wide as the screen. */
      max-inline-size: 400px;
      gap: 6px;
      margin: 0;
      padding: 0;
      list-style: none;
    }

    li {
      aspect-ratio: 1;
      border: 1px solid var(--pt-line);
      border-radius: 3px;
    }

    .full {
      border-color: var(--pt-accent);
      background: var(--pt-accent);
    }

    .newest {
      border-color: var(--pt-text);
      background: var(--pt-text);
    }

    .bar {
      block-size: 24px;
      border: 1px solid var(--pt-line);
      border-radius: 4px;
      overflow: hidden;
    }

    .bar div {
      block-size: 100%;
      background: var(--pt-accent);
    }
  `,
})
export class CartonGridComponent {
  readonly count = input.required<number>();
  readonly capacity = input.required<number>();

  /** Above this, a bar. 100 places are 10 rows of 10. */
  private static readonly mostPlaces = 100;

  protected readonly places = computed(() =>
    this.capacity() > CartonGridComponent.mostPlaces
      ? []
      : Array.from({ length: this.capacity() }, (_, index) =>
          index === this.count() - 1 ? 'newest' : index < this.count() ? 'full' : 'empty',
        ),
  );
  protected readonly percent = computed(() =>
    Math.min(100, (100 * this.count()) / Math.max(1, this.capacity())),
  );
}
