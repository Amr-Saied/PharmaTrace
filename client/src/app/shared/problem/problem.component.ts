import { Component, input } from '@angular/core';

/** Says what is wrong and what to do next. A screen reader reads it at once. */
@Component({
  selector: 'pt-problem',
  template: `
    <div aria-live="assertive">
      @if (text()) {
        <p class="problem">
          <svg viewBox="0 0 24 24" width="24" height="24" aria-hidden="true">
            <path
              d="M12 3 2 21h20L12 3Zm0 6v6m0 3v.5"
              fill="none"
              stroke="currentColor"
              stroke-width="2"
              stroke-linecap="round"
              stroke-linejoin="round"
            />
          </svg>
          {{ text() }}
        </p>
      }
    </div>
  `,
  styles: `
    /* Without a problem it takes no space, but a screen reader still watches it. */
    :host:not(:has(p)) {
      position: absolute;
    }

    .problem {
      display: flex;
      gap: 12px;
      margin: 0;
      padding: 16px;
      border: 1px solid var(--pt-refused);
      border-radius: var(--pt-radius-control);
      color: var(--pt-refused);
    }

    svg {
      flex: none;
    }
  `,
})
export class ProblemComponent {
  readonly text = input.required<string>();
}
