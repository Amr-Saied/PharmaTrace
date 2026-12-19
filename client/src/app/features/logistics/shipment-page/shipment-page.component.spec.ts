import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { Shipment } from '../shipment.model';
import { ShipmentPageComponent } from './shipment-page.component';

const url = '/api/v1/shipments/s1';
const pallet = {
  id: 'u1',
  sscc: '195060200000004120',
  isPallet: true,
  cartonCount: 9,
  boxCount: 450,
  arrivedAt: null as string | null,
  isLate: false,
};
const shipment: Shipment = {
  id: 's1',
  number: 'SH-1042',
  status: 'Draft',
  fromLocationId: 'l1',
  from: { companyName: 'Nile Pharma Factory', locationName: 'Main factory' },
  to: { companyName: 'Cairo Distribution', locationName: 'Cairo store' },
  palletCount: 1,
  cartonCount: 0,
  createdAt: '2026-12-18T10:00:00Z',
  shippedAt: null,
  cancelledAt: null,
  arrivedPalletCount: 0,
  arrivedCartonCount: 0,
  receivedAt: null,
  isIncoming: false,
};

describe('ShipmentPageComponent', () => {
  let fixture: ComponentFixture<ShipmentPageComponent>;
  let page: HTMLElement;
  let http: HttpTestingController;

  beforeEach(async () => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([])],
    });
    fixture = TestBed.createComponent(ShipmentPageComponent);
    page = fixture.nativeElement as HTMLElement;
    http = TestBed.inject(HttpTestingController);
    fixture.componentRef.setInput('id', 's1');
    fixture.detectChanges();
    await answer(url, shipment);
    await answerUnits([pallet]);
  });

  afterEach(() => {
    http.verify();
    document.querySelector('.cdk-overlay-container')?.remove();
  });

  it('loads a scanned carton', async () => {
    scan('095060200000004130');
    await answer(`${url}/scans`, {
      accepted: true,
      refusal: null,
      message: 'Carton is on the shipment. Scan the next one.',
      sscc: '095060200000004130',
      shipment: { ...shipment, cartonCount: 1 },
    });
    await answerUnits([
      { id: 'u2', sscc: '095060200000004130', isPallet: false, cartonCount: 0, boxCount: 50 },
      pallet,
    ]);

    expect(page.querySelector('.result')?.textContent).toContain('Accepted');
    expect(page.querySelector('.number')?.textContent).toBe('2');
    expect(page.textContent).toContain('Send 1 pallet, 1 carton');
    expect(page.textContent).toContain('9 cartons, 450 boxes');
  });

  it('shows why a pallet is refused', async () => {
    scan('195060200000004120');
    await answer(`${url}/scans`, {
      accepted: false,
      refusal: 'Expired',
      message: 'Batch A12 is expired. This pallet cannot be sent.',
      sscc: '195060200000004120',
      shipment,
    });

    expect(page.querySelector('.result')?.textContent).toContain('Batch A12 is expired');
    expect(page.querySelector('pt-last-scans li')?.textContent).toContain('Expired');
  });

  it('removes a pallet, and an empty shipment cannot be sent', async () => {
    click(page, 'Remove');
    const call = await answer(`${url}/units/u1`, { ...shipment, palletCount: 0 });
    await answerUnits([]);

    expect(call.method).toBe('DELETE');
    expect(page.textContent).toContain('nothing yet');
    expect(page.textContent).not.toContain('Send ');
  });

  it('sends only after a question, and then nothing can change', async () => {
    click(page, 'Send 1 pallet');
    await fixture.whenStable();
    http.expectNone(`${url}/ship`);

    click(document.querySelector('mat-dialog-container')!, 'Send 1 pallet');
    await answer(`${url}/ship`, {
      ...shipment,
      status: 'InTransit',
      shippedAt: '2026-12-18T11:00:00Z',
    });

    await vi.waitFor(() => {
      TestBed.tick();
      expect(page.querySelector('h1')?.textContent).toContain('On the way: SH-1042');
    });
    expect(page.querySelector('input')).toBeNull();
    expect(page.textContent).not.toContain('Remove');
    expect(page.textContent).not.toContain('Cancel shipment');
  });

  it('shows why it was not sent', async () => {
    click(page, 'Send 1 pallet');
    await fixture.whenStable();
    click(document.querySelector('mat-dialog-container')!, 'Send 1 pallet');
    const call = await vi.waitFor(() => http.expectOne(`${url}/ship`));
    call.flush(
      { title: 'Expired: batch A12. Remove it, then send.' },
      { status: 409, statusText: 'Conflict' },
    );

    await vi.waitFor(() => {
      TestBed.tick();
      expect(page.textContent).toContain('Expired: batch A12');
    });
    expect(page.querySelector('input')).not.toBeNull();
  });

  function scan(code: string): void {
    const field = page.querySelector('input')!;
    field.value = code;
    field.dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter' }));
  }

  function answerUnits(items: object[]) {
    return answer(`${url}/units`, { items, pageNumber: 1, pageSize: 20, total: items.length });
  }

  async function answer(address: string, body: object) {
    const call = await vi.waitFor(() => {
      TestBed.tick();
      return http.expectOne((request) => request.url === address);
    });
    call.flush(body);
    // Not whenStable: the page may ask for the next list at once.
    await new Promise((resolve) => setTimeout(resolve));
    TestBed.tick();
    return call.request;
  }

  function click(parent: Element, text: string): void {
    const button = [...parent.querySelectorAll('button')].find(
      (item) => item.textContent?.trim() === text,
    );
    if (!button) throw new Error(`No button "${text}"`);
    button.click();
  }
});
