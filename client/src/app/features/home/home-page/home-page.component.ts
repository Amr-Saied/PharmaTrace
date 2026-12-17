import { Component, inject, signal } from '@angular/core';
import { AuthService } from '@core/auth/auth.service';
import { IdentityService } from '@features/identity/identity.service';
import { messageFor } from '@shared/api/action';
import { PagerComponent } from '@shared/pager/pager.component';
import { ProblemComponent } from '@shared/problem/problem.component';

/** The start page of a company user, until the first work screens exist. */
@Component({
  selector: 'pt-home-page',
  imports: [PagerComponent, ProblemComponent],
  template: `
    <h1 class="pt-title">{{ user()?.companyName }}</h1>
    <p class="pt-quiet">Your work screens come later. For now you can see your locations.</p>

    <h2 class="pt-section-title">Locations</h2>
    @if (locations.error(); as error) {
      <pt-problem [text]="messageFor(error)" />
      <button type="button" class="pt-button again" (click)="locations.reload()">Try again</button>
    } @else if (locations.value(); as list) {
      <ul class="pt-list">
        @for (location of list.items; track location.id) {
          <li>
            <span>{{ location.name }}</span>
            <span class="pt-code pt-quiet">{{ location.gln }}</span>
          </li>
        } @empty {
          <li class="pt-quiet">No locations yet. Your Admin can add them.</li>
        }
      </ul>
      <pt-pager
        label="Pages of locations"
        [total]="list.total"
        [pageSize]="list.pageSize"
        [(page)]="page"
      />
    } @else {
      <p class="pt-quiet" role="status">Loading locations…</p>
    }
  `,
  styles: `
    :host {
      display: flex;
      flex-direction: column;
      gap: 16px;
    }

    h2 {
      margin-block-start: 24px;
    }

    .again {
      align-self: start;
    }
  `,
})
export class HomePageComponent {
  protected readonly user = inject(AuthService).user;
  protected readonly messageFor = messageFor;
  protected readonly page = signal(1);
  protected readonly locations = inject(IdentityService).readLocations(this.page);
}
