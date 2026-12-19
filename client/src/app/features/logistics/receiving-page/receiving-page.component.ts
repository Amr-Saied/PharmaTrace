import { DatePipe } from '@angular/common';
import { Component, inject, linkedSignal, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { messageFor } from '@shared/api/action';
import { PagerComponent } from '@shared/pager/pager.component';
import { ProblemComponent } from '@shared/problem/problem.component';
import { ShipmentNewsComponent } from '../shipment-news/shipment-news.component';
import { ShipmentStatus, loadText, missingText, placeText } from '../shipment.model';
import { ShipmentService } from '../shipment.service';

/** The shipments that come to the own company. */
@Component({
  selector: 'pt-receiving-page',
  imports: [DatePipe, PagerComponent, ProblemComponent, RouterLink, ShipmentNewsComponent],
  templateUrl: './receiving-page.component.html',
  styleUrl: '../../catalog/catalog-page.css',
})
export class ReceivingPageComponent {
  protected readonly messageFor = messageFor;
  protected readonly loadText = loadText;
  protected readonly missingText = missingText;
  protected readonly placeText = placeText;

  protected readonly choices: { status: ShipmentStatus; text: string; empty: string }[] = [
    { status: 'InTransit', text: 'On the way', empty: 'No shipment is on the way to you.' },
    {
      status: 'ReceivedWithDifferences',
      text: 'With differences',
      empty: 'No shipment arrived with differences.',
    },
    { status: 'Received', text: 'Complete', empty: 'No shipment arrived complete yet.' },
  ];
  protected readonly choice = signal(this.choices[0]);
  protected readonly page = linkedSignal({ source: this.choice, computation: () => 1 });
  protected readonly shipments = inject(ShipmentService).readShipments(() => ({
    direction: 'Incoming',
    status: this.choice().status,
    page: this.page(),
  }));
}
