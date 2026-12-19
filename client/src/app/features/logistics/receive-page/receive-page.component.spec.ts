import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { Shipment } from '../shipment.model';
import { ReceivePageComponent } from './receive-page.component';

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
const carton = { ...pallet, id: 'u2', sscc: '095060200000004130', isPallet: false, boxCount: 50 };
const shipment: Shipment = {
  id: 's1',
  number: 'SH-1042',
  status: 'InTransit',
  fromLocationId: 'l1',
  from: { companyName: 'Nile Pharma Factory', locationName: 'Main factory' },
  to: { companyName: 'Cairo Distribution', locationName: 'Cairo store' },
  palletCount: 1,
  cartonCount: 1,
  createdAt: '2026-12-18T10:00:00Z',
  shippedAt: '2026-12-18T11:00:00Z',
  cancelledAt: null,
  arrivedPalletCount: 0,
  arrivedCartonCount: 0,
  receivedAt: null,
  isIncoming: true,
};
const palletArrived: Shipment = { ...shipment, arrivedPalletCount: 1 };

describe('ReceivePageComponent', () => {
  let fixture: ComponentFixture<ReceivePageComponent>;
  let page: HTMLElement;
  let http: HttpTestingController;

  beforeEach(async () => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([])],
    });
    fixture = TestBed.createComponent(ReceivePageComponent);
    page = fixture.nativeElement as HTMLElement;
    http = TestBed.inject(HttpTestingController);
    fixture.componentRef.setInput('id', 's1');
    fixture.detectChanges();
    await answer(url, shipment);
    await answerList('units', [carton, pallet]);
    await answerList('extras', []);
  });

  afterEach(() => {
    http.verify();
    document.querySelector('.cdk-overlay-container')?.remove();
  });

  it('cannot finish before the first scan, then counts what arrived', async () => {
    expect(page.textContent).not.toContain('Finish');

    await scanPallet();

    expect(page.querySelector('.result')?.textContent).toContain('Arrived');
    expect(page.querySelector('.count')?.textContent).toContain('1 of 2 arrived');
    expect(page.querySelectorAll('pt-arrival-grid .arrived')).toHaveLength(1);
    expect(page.querySelector('pt-arrival-grid .missing')?.textContent).toContain('Missing');
    expect(page.textContent).toContain('Finish with 1 carton missing');
  });

  it('refuses a unit that is not in the shipment and shows it in the report', async () => {
    scan('095060300000000012');
    await answer(`${url}/arrivals`, {
      accepted: false,
      isLate: false,
      refusal: 'NotInShipment',
      message: 'Not in this shipment. Put it aside.',
      sscc: '095060300000000012',
      shipment,
    });
    await answerList('extras', [{ sscc: '095060300000000012', scannedAt: '2026-12-18T12:00:00Z' }]);

    expect(page.querySelector('.result')?.textContent).toContain('Put it aside');
    expect(page.querySelector('pt-shipment-extras')?.textContent).toContain('095060 300000 000012');
  });

  it('asks before it finishes with a missing carton, and a lost answer uses the same key', async () => {
    await scanPallet();
    await finishInDialog();
    const first = await waitFor(`${url}/receive`);
    first.error(new ProgressEvent('error'));
    await settle();
    expect(page.textContent).toContain('does not answer');

    document.querySelector('.cdk-overlay-container')?.replaceChildren();
    await finishInDialog();
    const second = await waitFor(`${url}/receive`);
    const key = first.request.headers.get('Idempotency-Key');
    expect(key).toBeTruthy();
    expect(second.request.headers.get('Idempotency-Key')).toBe(key);
    second.flush({
      ...palletArrived,
      status: 'ReceivedWithDifferences',
      receivedAt: '2026-12-18T13:00:00Z',
    });
    await settle();

    expect(page.querySelector('h1')?.textContent).toContain('Received: SH-1042');
    expect(page.querySelector('.result')?.textContent).toContain('Missing: 1 carton');
    expect(page.querySelector('pt-scan-field')?.textContent).toContain('missing unit');
  });

  it('finishes a complete shipment without a question', async () => {
    const all = { ...palletArrived, arrivedCartonCount: 1 };
    await scanPallet(all);
    expect(page.querySelector('input')).toBeNull();

    click(page, 'Finish shipment');
    await answer(`${url}/receive`, {
      ...all,
      status: 'Received',
      receivedAt: '2026-12-18T13:00:00Z',
    });

    expect(page.querySelector('.result')?.textContent).toContain('Everything arrived');
  });

  async function scanPallet(after = palletArrived): Promise<void> {
    scan(pallet.sscc);
    await answer(`${url}/arrivals`, {
      accepted: true,
      isLate: false,
      refusal: null,
      message: 'This pallet is in the shipment. Scan the next one.',
      sscc: pallet.sscc,
      shipment: after,
    });
    await answerList('units', [carton, { ...pallet, arrivedAt: '2026-12-18T12:00:00Z' }]);
  }

  async function finishInDialog(): Promise<void> {
    click(page, 'Finish with 1 carton missing');
    await vi.waitFor(() => {
      TestBed.tick();
      click(document.querySelector('mat-dialog-container')!, 'Finish with 1 carton missing');
    });
  }

  function scan(code: string): void {
    const field = page.querySelector('input')!;
    field.value = code;
    field.dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter' }));
  }

  function answerList(list: string, items: object[]) {
    return answer(`${url}/${list}`, { items, pageNumber: 1, pageSize: 20, total: items.length });
  }

  function waitFor(address: string) {
    return vi.waitFor(() => {
      TestBed.tick();
      return http.expectOne((request) => request.url === address);
    });
  }

  async function answer(address: string, body: object) {
    (await waitFor(address)).flush(body);
    await settle();
  }

  async function settle(): Promise<void> {
    await new Promise((resolve) => setTimeout(resolve));
    TestBed.tick();
  }

  function click(parent: Element, text: string): void {
    const button = [...parent.querySelectorAll('button')].find(
      (item) => item.textContent?.trim() === text,
    );
    if (!button) throw new Error(`No button "${text}"`);
    button.click();
  }
});
