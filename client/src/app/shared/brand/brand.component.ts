import { Component } from '@angular/core';

/** The logo and the product name. The logo is a small DataMatrix, the code on every box. */
@Component({
  selector: 'pt-brand',
  template: `
    <svg width="24" height="24" viewBox="0 0 24 24" aria-hidden="true">
      <path
        fill="currentColor"
        d="M0 0h5v19h19v5H0zM9 0h5v5H9zM19 4h5v5h-5zM9 9h5v5H9zM14 5h5v4h-5zM19 13h5v3h-5z"
      />
    </svg>
    <span>PharmaTrace</span>
  `,
  styles: `
    :host {
      display: inline-flex;
      align-items: center;
      gap: 12px;
      color: var(--pt-text);
      font-size: 20px;
      font-weight: 700;
    }

    svg {
      flex: none;
      color: var(--pt-accent);
    }
  `,
})
export class BrandComponent {}
