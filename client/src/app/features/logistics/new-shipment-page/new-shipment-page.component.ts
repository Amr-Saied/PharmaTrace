import { Component, effect, inject, linkedSignal, signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';
import { Router, RouterLink } from '@angular/router';
import { IdentityService } from '@features/identity/identity.service';
import { Action, messageFor } from '@shared/api/action';
import { PagerComponent } from '@shared/pager/pager.component';
import { ProblemComponent } from '@shared/problem/problem.component';
import { debounceTime, map } from 'rxjs';
import { Destination, placeText } from '../shipment.model';
import { ShipmentService } from '../shipment.service';

/** First the place where the goods are, then the place where they go. */
@Component({
  selector: 'pt-new-shipment-page',
  imports: [
    MatFormFieldModule,
    MatInputModule,
    MatSelectModule,
    PagerComponent,
    ProblemComponent,
    ReactiveFormsModule,
    RouterLink,
  ],
  templateUrl: './new-shipment-page.component.html',
  styleUrl: '../../catalog/catalog-page.css',
})
export class NewShipmentPageComponent {
  private readonly shipments = inject(ShipmentService);
  private readonly router = inject(Router);

  protected readonly messageFor = messageFor;
  protected readonly placeText = placeText;
  protected readonly places = inject(IdentityService).readLocations(() => 1);
  protected readonly from = signal('');

  protected readonly searchField = new FormControl('', { nonNullable: true });
  protected readonly search = toSignal(
    this.searchField.valueChanges.pipe(
      debounceTime(300),
      map((text) => text.trim()),
    ),
    { initialValue: '' },
  );
  protected readonly page = linkedSignal({ source: this.search, computation: () => 1 });
  protected readonly destinations = this.shipments.readDestinations(() => ({
    search: this.search(),
    page: this.page(),
  }));
  protected readonly create = new Action();

  constructor() {
    // With only one own place, it is chosen at once.
    effect(() => {
      const places = this.places.value()?.items;
      if (places?.length === 1) {
        this.from.set(places[0].id);
      }
    });
  }

  protected async sendTo(destination: Destination): Promise<void> {
    await this.create.run(async () => {
      const shipment = await this.shipments.create(this.from(), destination.locationId);
      await this.router.navigate(['/shipments', shipment.id]);
    });
  }
}
