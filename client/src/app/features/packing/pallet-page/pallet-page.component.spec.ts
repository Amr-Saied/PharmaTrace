import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { Pallet } from '../packing.model';
import { PalletPageComponent } from './pallet-page.component';

const url = '/api/v1/pallets/p1';
const carton = {
  id: 'c1',
  sscc: '095060200000004123',
  productName: 'Demorin',
  batchNumber: 'A12',
  boxCount: 50,
};
const pallet: Pallet = {
  id: 'p1',
  sscc: '195060200000004120',
  status: 'Open',
  locationId: 'l1',
  locationName: 'Main factory',
  cartonCount: 1,
  openedAt: '2026-12-18T10:00:00Z',
  closedAt: null,
  shipmentId: null,
};

describe('PalletPageComponent', () => {
  let fixture: ComponentFixture<PalletPageComponent>;
  let page: HTMLElement;
  let http: HttpTestingController;

  beforeEach(async () => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([])],
    });
    fixture = TestBed.createComponent(PalletPageComponent);
    page = fixture.nativeElement as HTMLElement;
    http = TestBed.inject(HttpTestingController);
    fixture.componentRef.setInput('id', 'p1');
    fixture.detectChanges();
    await answer(url, pallet);
    await answerCartons([carton]);
  });

  afterEach(() => {
    http.verify();
    document.querySelector('.cdk-overlay-container')?.remove();
  });

  it('adds a carton and shows it in the list', async () => {
    scan('095060200000004130');
    await answer(`${url}/scans`, {
      accepted: true,
      refusal: null,
      message: 'Carton 2 is on the pallet. Scan the next carton.',
      sscc: '095060200000004130',
      pallet: { ...pallet, cartonCount: 2 },
    });
    await answerCartons([carton, { ...carton, id: 'c2', batchNumber: 'B7' }]);

    expect(page.querySelector('.result')?.textContent).toContain('Accepted');
    expect(page.textContent).toContain('Close pallet with 2 cartons');
    expect(page.querySelector('.unit')?.textContent).toContain('batch B7');
  });

  it('shows why a carton is refused', async () => {
    scan('095060200000004123');
    await answer(`${url}/scans`, {
      accepted: false,
      refusal: 'OtherPlace',
      message: 'This carton belongs to Factory warehouse. Put it aside.',
      sscc: '095060200000004123',
      pallet,
    });

    expect(page.querySelector('.result')?.textContent).toContain('belongs to Factory warehouse');
    expect(page.querySelector('pt-last-scans li')?.textContent).toContain('From another place');
  });

  it('takes a carton off again', async () => {
    click(page, 'Remove');
    const call = await answer(`${url}/cartons/c1`, { ...pallet, cartonCount: 0 });
    await answerCartons([]);

    expect(call.method).toBe('DELETE');
    expect(page.textContent).not.toContain('Close pallet');
    expect(page.textContent).not.toContain('On this pallet');
  });

  it('closes only after a question, and then nothing can change', async () => {
    click(page, 'Close pallet with 1 carton');
    await fixture.whenStable();
    http.expectNone(`${url}/close`);

    click(document.querySelector('mat-dialog-container')!, 'Close pallet with 1 carton');
    await answer(`${url}/close`, { ...pallet, status: 'Closed', closedAt: '2026-12-18T11:00:00Z' });

    await vi.waitFor(() => {
      TestBed.tick();
      expect(page.querySelector('h1')?.textContent).toContain('Pallet closed');
    });
    expect(page.querySelector('input')).toBeNull();
    expect(page.textContent).not.toContain('Remove');
  });

  function scan(code: string): void {
    const field = page.querySelector('input')!;
    field.value = code;
    field.dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter' }));
  }

  function answerCartons(items: object[]) {
    return answer('/api/v1/cartons', { items, pageNumber: 1, pageSize: 20, total: items.length });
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
