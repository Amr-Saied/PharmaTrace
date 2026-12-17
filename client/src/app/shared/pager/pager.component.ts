import { Component, computed, input, model } from '@angular/core';

/** Moves between the pages of a list. It is hidden when everything is on one page. */
@Component({
  selector: 'pt-pager',
  template: `
    @if (pages() > 1) {
      <nav class="pt-actions" [attr.aria-label]="label()">
        <button
          type="button"
          class="pt-button"
          [disabled]="page() <= 1"
          (click)="page.set(page() - 1)"
        >
          Previous
        </button>
        <span>Page {{ page() }} of {{ pages() }}</span>
        <button
          type="button"
          class="pt-button"
          [disabled]="page() >= pages()"
          (click)="page.set(page() + 1)"
        >
          Next
        </button>
      </nav>
    }
  `,
})
export class PagerComponent {
  readonly label = input.required<string>();
  readonly total = input.required<number>();
  readonly pageSize = input.required<number>();
  readonly page = model.required<number>();

  protected readonly pages = computed(() => Math.ceil(this.total() / this.pageSize()));
}
