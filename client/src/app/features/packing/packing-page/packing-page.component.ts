import { DatePipe } from '@angular/common';
import { Component, computed, effect, inject, linkedSignal, signal } from '@angular/core';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatSelectModule } from '@angular/material/select';
import { Router, RouterLink } from '@angular/router';
import { IdentityService } from '@features/identity/identity.service';
import { Action, messageFor } from '@shared/api/action';
import { PagerComponent } from '@shared/pager/pager.component';
import { ProblemComponent } from '@shared/problem/problem.component';
import { Carton, Pallet, UnitStatus, counted, ssccGroups } from '../packing.model';
import { PackingService } from '../packing.service';

/** Where the operator chooses the packing place, then continues a carton or opens a new one. */
@Component({
  selector: 'pt-packing-page',
  imports: [
    DatePipe,
    MatFormFieldModule,
    MatSelectModule,
    PagerComponent,
    ProblemComponent,
    RouterLink,
  ],
  templateUrl: './packing-page.component.html',
  styleUrl: '../../catalog/catalog-page.css',
})
export class PackingPageComponent {
  private readonly packing = inject(PackingService);
  private readonly router = inject(Router);

  protected readonly messageFor = messageFor;
  protected readonly ssccGroups = ssccGroups;
  protected readonly counted = counted;
  protected readonly locations = inject(IdentityService).readLocations(() => 1);
  protected readonly location = signal(this.packing.savedLocation);
  /** The lists show open units first, because that is the work to do. */
  protected readonly status = signal<UnitStatus>('Open');

  // Another place or another status starts on page 1.
  private readonly filter = computed(() => ({
    locationId: this.location(),
    status: this.status(),
  }));
  protected readonly cartonPage = linkedSignal({ source: this.filter, computation: () => 1 });
  protected readonly palletPage = linkedSignal({ source: this.filter, computation: () => 1 });
  protected readonly cartons = this.packing.readCartons(() => ({
    ...this.filter(),
    page: this.cartonPage(),
  }));
  protected readonly pallets = this.packing.readPallets(() => ({
    ...this.filter(),
    page: this.palletPage(),
  }));
  protected readonly open = new Action();

  protected readonly locationName = computed(
    () => this.locations.value()?.items.find((place) => place.id === this.location())?.name,
  );

  constructor() {
    // A remembered place that is gone is forgotten. With only one place, it is chosen at once.
    effect(() => {
      const places = this.locations.value()?.items;
      if (places && !places.some((place) => place.id === this.location())) {
        this.choose(places.length === 1 ? places[0].id : '');
      }
    });
  }

  protected choose(locationId: string): void {
    this.location.set(locationId);
    this.packing.savedLocation = locationId;
  }

  protected async openCarton(): Promise<void> {
    let created: Carton | undefined;
    if (
      await this.open.run(
        async () => void (created = await this.packing.openCarton(this.location())),
      )
    ) {
      await this.router.navigate(['/packing/cartons', created!.id]);
    }
  }

  protected async openPallet(): Promise<void> {
    let created: Pallet | undefined;
    if (
      await this.open.run(
        async () => void (created = await this.packing.openPallet(this.location())),
      )
    ) {
      await this.router.navigate(['/packing/pallets', created!.id]);
    }
  }
}
