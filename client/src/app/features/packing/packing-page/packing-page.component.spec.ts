import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { PackingPageComponent } from './packing-page.component';

const place = (id: string, name: string) => ({ id, companyId: 'f1', gln: '9506000000017', name });

describe('PackingPageComponent', () => {
  let fixture: ComponentFixture<PackingPageComponent>;
  let page: HTMLElement;
  let http: HttpTestingController;

  beforeEach(() => {
    localStorage.clear();
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([])],
    });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    http.verify();
    localStorage.clear();
  });

  it('chooses the only place, remembers it and opens a new carton', async () => {
    await open([place('l1', 'Packing hall')]);
    await answer('/api/v1/cartons', { items: [], pageNumber: 1, pageSize: 50, total: 0 });
    await answer('/api/v1/pallets', { items: [], pageNumber: 1, pageSize: 50, total: 0 });

    expect(localStorage.getItem('pt.packing.location')).toBe('l1');
    expect(page.textContent).toContain('No open carton here.');

    const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    [...page.querySelectorAll('button')]
      .find((button) => button.textContent?.trim() === 'Open a new carton')!
      .click();
    const call = await vi.waitFor(() => http.expectOne({ method: 'POST', url: '/api/v1/cartons' }));
    expect(call.request.body).toEqual({ locationId: 'l1' });
    call.flush({ id: 'c9' });
    await vi.waitFor(() => expect(navigate).toHaveBeenCalledWith(['/packing/cartons', 'c9']));
  });

  it('shows the open cartons of the remembered place', async () => {
    localStorage.setItem('pt.packing.location', 'l2');
    await open([place('l1', 'Hall 1'), place('l2', 'Hall 2')]);
    const call = await answer('/api/v1/cartons', {
      items: [
        {
          id: 'c1',
          sscc: '095060200000004123',
          batchNumber: 'A12',
          productName: 'Demorin',
          boxCount: 12,
          capacity: 50,
        },
      ],
      pageNumber: 1,
      pageSize: 50,
      total: 1,
    });

    const pallets = await answer('/api/v1/pallets', {
      items: [{ id: 'p1', sscc: '195060200000004120', cartonCount: 1 }],
      pageNumber: 1,
      pageSize: 50,
      total: 1,
    });

    expect(pallets.get('locationId')).toBe('l2');
    expect(page.textContent).toContain('195060 200000 004120');
    expect(page.textContent).toContain('1 carton, opened');
    expect(call.get('locationId')).toBe('l2');
    expect(call.get('status')).toBe('Open');
    expect(page.textContent).toContain('Open cartons at Hall 2');
    expect(page.textContent).toContain('095060 200000 004123');
    expect(page.textContent).toContain('12 of 50 boxes');
  });

  it('shows the closed ones after a click on Closed', async () => {
    const empty = { items: [], pageNumber: 1, pageSize: 20, total: 0 };
    await open([place('l1', 'Hall 1')]);
    await answer('/api/v1/cartons', empty);
    await answer('/api/v1/pallets', empty);

    [...page.querySelectorAll('button')]
      .find((button) => button.textContent?.trim() === 'Closed')!
      .click();
    const cartons = await answer('/api/v1/cartons', {
      ...empty,
      items: [
        {
          id: 'c1',
          sscc: '095060200000004123',
          status: 'Closed',
          batchNumber: 'A1',
          palletId: 'p1',
        },
        {
          id: 'c2',
          sscc: '095060200000004130',
          status: 'Closed',
          batchNumber: 'A1',
          palletId: null,
        },
      ],
      total: 25,
    });
    await answer('/api/v1/pallets', empty);

    expect(cartons.get('status')).toBe('Closed');
    const rows = [...page.querySelectorAll('li')].map((row) => row.textContent);
    expect(rows[0]).toContain('On a pallet');
    expect(rows[1]).toContain('Not on a pallet yet');
    expect(page.textContent).toContain('Page 1 of 2');
    expect(page.textContent).toContain('No closed pallet here yet.');
  });

  it('waits for a choice when there are many places', async () => {
    await open([place('l1', 'Hall 1'), place('l2', 'Hall 2')]);

    http.expectNone('/api/v1/cartons');
    expect(page.textContent).not.toContain('Open a new carton');
  });

  async function open(places: object[]): Promise<void> {
    fixture = TestBed.createComponent(PackingPageComponent);
    page = fixture.nativeElement as HTMLElement;
    fixture.detectChanges();
    await answer('/api/v1/locations', {
      items: places,
      pageNumber: 1,
      pageSize: 20,
      total: places.length,
    });
  }

  async function answer(url: string, body: object) {
    const call = await vi.waitFor(() => {
      TestBed.tick();
      return http.expectOne((request) => request.url === url);
    });
    call.flush(body);
    // Not whenStable: the page may ask for the next list at once.
    await Promise.resolve();
    TestBed.tick();
    return call.request.params;
  }
});
