import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { NewShipmentPageComponent } from './new-shipment-page.component';

describe('NewShipmentPageComponent', () => {
  it('sends from the only own place to the chosen place', async () => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([])],
    });
    const http = TestBed.inject(HttpTestingController);
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    const fixture = TestBed.createComponent(NewShipmentPageComponent);
    const page = fixture.nativeElement as HTMLElement;
    fixture.detectChanges();

    const own = { id: 'l1', name: 'Main factory' };
    const list = (items: object[]) => ({ items, pageNumber: 1, pageSize: 20, total: items.length });
    http.expectOne((request) => request.url === '/api/v1/locations').flush(list([own]));
    http
      .expectOne((request) => request.url === '/api/v1/shipments/destinations')
      .flush(
        list([
          { locationId: 'l1', companyName: 'Nile', locationName: 'Main factory', gln: '1' },
          { locationId: 'l2', companyName: 'Cairo', locationName: 'Cairo store', gln: '2' },
        ]),
      );
    await fixture.whenStable();

    // The own place is the start, so it is no destination.
    const buttons = [...page.querySelectorAll<HTMLButtonElement>('li button')];
    expect(buttons.map((button) => button.getAttribute('aria-label'))).toEqual([
      'Send to Cairo, Cairo store',
    ]);

    buttons[0].click();
    const call = http.expectOne('/api/v1/shipments');
    expect(call.request.body).toEqual({ fromLocationId: 'l1', toLocationId: 'l2' });
    call.flush({ id: 's1' });
    await vi.waitFor(() => expect(navigate).toHaveBeenCalledWith(['/shipments', 's1']));
    http.verify();
  });
});
