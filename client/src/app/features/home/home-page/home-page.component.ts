import { Component } from '@angular/core';

/** A simple start page until the first work screens exist. */
@Component({
  selector: 'pt-home-page',
  template: `
    <h1>Welcome</h1>
    <p>There are no work screens yet. Companies, locations and users come next.</p>
  `,
  styles: `
    h1 {
      margin: 0;
      font-size: 36px;
      font-weight: 700;
    }

    p {
      color: var(--pt-text-quiet);
    }
  `,
})
export class HomePageComponent {}
