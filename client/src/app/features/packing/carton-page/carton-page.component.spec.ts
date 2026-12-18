import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { Carton, ScanResult } from '../packing.model';
import { CartonPageComponent } from './carton-page.component';

const open: Carton = {
  id: 'c1',
  sscc: '095060200000004123',
  status: 'Open',
  locationId: 'l1',
  locationName: 'Packing hall',
  batchId: 'b1',
  productName: 'Demorin 250 mg',
  batchNumber: 'A12',
  expiryDate: '2028-04-30',
  boxCount: 31,
  capacity: 50,
  openedAt: '2026-12-18T10:00:00Z',
  closedAt: null,
  palletId: null,
  shipmentId: null,
};

describe('CartonPageComponent', () => {
  let fixture: ComponentFixture<CartonPageComponent>;
  let page: HTMLElement;
  let http: HttpTestingController;

  beforeEach(async () => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([])],
    });
    fixture = TestBed.createComponent(CartonPageComponent);
    page = fixture.nativeElement as HTMLElement;
    http = TestBed.inject(HttpTestingController);
    fixture.componentRef.setInput('id', 'c1');
    fixture.detectChanges();
    await answer('/api/v1/cartons/c1', open);
  });

  afterEach(() => {
    http.verify();
    document.querySelector('.cdk-overlay-container')?.remove();
  });

  it('shows the carton as in the design, with the cursor in the scan field', () => {
    expect(page.textContent).toContain('095060 200000 004123');
    expect(page.querySelector('.count')?.textContent).toContain('31 of 50 boxes');
    expect(page.querySelectorAll('pt-carton-grid li')).toHaveLength(50);
    expect(page.querySelectorAll('pt-carton-grid .full')).toHaveLength(30);
    expect(document.activeElement).toBe(page.querySelector('input'));
  });

  it('shows an accepted box, then a refused one, and lists both', async () => {
    await scan('(01)09506000134352(21)K7M2QX9RT4', {
      accepted: true,
      refusal: null,
      message: 'Box 32 is in the carton. Scan the next box.',
      serial: 'K7M2QX9RT4',
      carton: { ...open, boxCount: 32 },
    });

    expect(page.querySelector('.result')?.className).toContain('accepted');
    expect(page.textContent).toContain('Box 32 is in the carton.');
    expect(page.textContent).toContain('Close carton with 32 boxes');

    await scan('K7M2QX9RT4', {
      accepted: false,
      refusal: 'AlreadyInThisCarton',
      message: 'Already in this carton. Put this box aside.',
      serial: 'K7M2QX9RT4',
      carton: { ...open, boxCount: 32 },
    });

    expect(page.querySelector('.result')?.textContent).toContain('Refused');
    const rows = [...page.querySelectorAll('pt-last-scans li')].map((row) => row.textContent);
    expect(rows[0]).toContain('Already in this carton');
    expect(rows[1]).toContain('Added');
    expect(document.activeElement).toBe(page.querySelector('input'));
  });

  it('takes the last box out again', async () => {
    expect(page.textContent).not.toContain('Remove the last box');
    await scan('K7M2QX9RT4', {
      accepted: true,
      refusal: null,
      message: 'Box 32 is in the carton. Scan the next box.',
      serial: 'K7M2QX9RT4',
      carton: { ...open, boxCount: 32 },
    });

    click('Remove the last box');
    const call = await vi.waitFor(() => http.expectOne('/api/v1/cartons/c1/boxes/K7M2QX9RT4'));
    expect(call.request.method).toBe('DELETE');
    call.flush(open);
    await fixture.whenStable();

    expect(page.textContent).toContain('Box K7M2QX9RT4 is out of the carton.');
    expect(page.textContent).not.toContain('Remove the last box');
  });

  it('asks before it closes a carton that is not full', async () => {
    click('Close carton with 31 boxes');
    await fixture.whenStable();
    const dialog = document.querySelector('mat-dialog-container')!;
    expect(dialog.textContent).toContain('It has 31 of 50 boxes.');
    http.expectNone('/api/v1/cartons/c1/close');

    [...dialog.querySelectorAll('button')]
      .find((button) => button.textContent?.trim() === 'Close carton with 31 boxes')!
      .click();
    await answer('/api/v1/cartons/c1/close', {
      ...open,
      status: 'Closed',
      closedAt: '2026-12-18T11:00:00Z',
    });

    // The dialog closes with an animation, so the answer comes a moment later.
    await vi.waitFor(() => {
      TestBed.tick();
      expect(page.querySelector('h1')?.textContent).toContain('Carton closed');
    });
    expect(page.querySelector('input')).toBeNull();
    expect(page.querySelector('.result')?.textContent).toContain(
      'The carton is closed with 31 boxes.',
    );
    expect(page.textContent).toContain('Open a new carton');
  });

  it('says when a scan was not saved', async () => {
    page.querySelector('input')!.value = 'K7M2QX9RT4';
    page.querySelector('input')!.dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter' }));
    const call = await vi.waitFor(() => http.expectOne('/api/v1/cartons/c1/scans'));
    call.flush(null, { status: 0, statusText: 'Offline' });
    await fixture.whenStable();

    expect(page.querySelector('.result')?.textContent).toContain('Not saved');
    expect(page.textContent).toContain('Check your connection');
  });

  async function scan(code: string, result: ScanResult): Promise<void> {
    const field = page.querySelector('input')!;
    field.value = code;
    field.dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter' }));
    expect(field.value).toBe('');
    const call = await vi.waitFor(() => http.expectOne('/api/v1/cartons/c1/scans'));
    expect(call.request.body).toEqual({ code });
    call.flush(result);
    await fixture.whenStable();
  }

  async function answer(url: string, body: object): Promise<void> {
    const call = await vi.waitFor(() => {
      TestBed.tick();
      return http.expectOne((request) => request.url === url);
    });
    call.flush(body);
    await fixture.whenStable();
  }

  function click(text: string): void {
    const button = [...page.querySelectorAll('button')].find(
      (item) => item.textContent?.trim() === text,
    );
    if (!button) throw new Error(`No button "${text}"`);
    button.click();
  }
});
