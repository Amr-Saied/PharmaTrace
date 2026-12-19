import { DatePipe } from '@angular/common';
import { Component, inject, linkedSignal, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { messageFor } from '@shared/api/action';
import { PagerComponent } from '@shared/pager/pager.component';
import { ProblemComponent } from '@shared/problem/problem.component';
import { ShipmentNewsComponent } from '../shipment-news/shipment-news.component';
import { ShipmentStatus, loadText, missingText, placeText } from '../shipment.model';
import { ShipmentService } from '../shipment.service';

/** The shipments that the own company prepares and sends. */
@Component({
  selector: 'pt-shipments-page',
  imports: [DatePipe, PagerComponent, ProblemComponent, RouterLink, ShipmentNewsComponent],
  templateUrl: './shipments-page.component.html',
  styleUrl: '../../catalog/catalog-page.css',
})
export class ShipmentsPageComponent {
  protected readonly messageFor = messageFor;
  protected readonly loadText = loadText;
  protected readonly missingText = missingText;
  protected readonly placeText = placeText;

  protected readonly choices: { status: ShipmentStatus; text: string; empty: string }[] = [
    { status: 'Draft', text: 'Loading', empty: 'No shipment is being loaded.' },
    { status: 'InTransit', text: 'On the way', empty: 'No shipment is on the way.' },
    { status: 'Received', text: 'Arrived', empty: 'No shipment arrived complete yet.' },
    {
      status: 'ReceivedWithDifferences',
      text: 'With differences',
      empty: 'No shipment arrived with differences.',
    },
    { status: 'Cancelled', text: 'Cancelled', empty: 'No shipment was cancelled.' },
  ];
  protected readonly choice = signal(this.choices[0]);
  protected readonly page = linkedSignal({ source: this.choice, computation: () => 1 });
  protected readonly shipments = inject(ShipmentService).readShipments(() => ({
    direction: 'Outgoing',
    status: this.choice().status,
    page: this.page(),
  }));
}
