import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { AuthService } from '@core/auth/auth.service';
import { BatchWithProduct } from '@features/catalog/catalog.model';
import { ProductionLiveService } from '../production-live.service';
import { BatchPageComponent } from './batch-page.component';

const planned: BatchWithProduct = {
  id: 'b1',
  productId: 'p1',
  productName: 'Demorin 250 mg',
  gtin: '09506000134352',
  boxesPerCarton: 50,
  batchNumber: 'B-1',
  expiryDate: '2080-03-09',
  plannedQuantity: 1000,
  status: 'Planned',
};
const box = {
  id: 1,
  serial: '7KX4M9QZ2HTB',
  status: 'SerialReserved',
  code: '(01)09506000134352(17)800309(10)B-1(21)7KX4M9QZ2HTB',
};

describe('BatchPageComponent', () => {
  let fixture: ComponentFixture<BatchPageComponent>;
  let page: HTMLElement;
  let http: HttpTestingController;
  let lineChanged: () => void;
  const stopLive = vi.fn();

  afterEach(() => {
    http.verify();
    document.querySelector('.cdk-overlay-container')?.remove();
  });

  it('starts production only after a confirmation, then shows the boxes', async () => {
    await open('FactoryOperator', planned);
    click(page, 'Start production');
    await fixture.whenStable();
    const dialog = document.querySelector('mat-dialog-container')!;
    expect(dialog.textContent).toContain('1,000 serial numbers');
    http.expectNone('/api/v1/batches/b1/start');

    click(dialog, 'Start production');
    (await vi.waitFor(() => http.expectOne('/api/v1/batches/b1/start'))).flush({});
    await answer('/api/v1/batches/b1', { ...planned, status: 'Active' });
    await answer('/api/v1/batches/b1/progress', { good: 0, bad: 0, waiting: 1000 });
    await answer('/api/v1/batches/b1/boxes', boxes());

    expect(page.textContent).toContain('7KX4M9QZ2HTB');
    expect(page.textContent).not.toContain('Start production');
  });

  it('lets the Admin look, but not start', async () => {
    await open('Admin', planned);

    expect(page.textContent).toContain('Batch B-1');
    expect(page.querySelectorAll('button')).toHaveLength(0);
  });

  it('draws the DataMatrix of a box', async () => {
    await open('Admin', { ...planned, status: 'Active' });
    await answer('/api/v1/batches/b1/progress', { good: 0, bad: 0, waiting: 1000 });
    await answer('/api/v1/batches/b1/boxes', boxes());

    click(page, 'Show code');
    await fixture.whenStable();

    const dialog = document.querySelector('mat-dialog-container')!;
    expect(dialog.textContent).toContain(box.code);
    expect(dialog.querySelector('img')?.src).toMatch(/^data:image\/svg\+xml,%3Csvg/);
  });

  it('follows the production line until the page closes', async () => {
    await open('FactoryOperator', { ...planned, status: 'Active' });
    await answer('/api/v1/batches/b1/progress', { good: 0, bad: 0, waiting: 1000 });
    await answer('/api/v1/batches/b1/boxes', boxes());

    lineChanged();
    await answer('/api/v1/batches/b1/progress', { good: 979, bad: 21, waiting: 0 });
    await answer('/api/v1/batches/b1/boxes', boxes('Commissioned'));

    const numbers = [...page.querySelectorAll('dd')].map((number) => number.textContent);
    expect(numbers).toEqual(['979', '21', '0']);
    expect(page.textContent).toContain('Production is finished');
    expect(page.querySelector('pt-batch-boxes li')?.textContent).toContain('Good');

    fixture.destroy();
    expect(stopLive).toHaveBeenCalled();
  });

  async function open(role: string, batch: BatchWithProduct): Promise<void> {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        { provide: AuthService, useValue: { user: signal({ role }) } },
        {
          provide: ProductionLiveService,
          useValue: {
            watch: (_: () => string, changed: () => void) => {
              lineChanged = changed;
              return { connected: signal(true), stop: stopLive };
            },
          },
        },
      ],
    });
    fixture = TestBed.createComponent(BatchPageComponent);
    page = fixture.nativeElement as HTMLElement;
    http = TestBed.inject(HttpTestingController);
    fixture.componentRef.setInput('id', 'b1');
    fixture.detectChanges();
    await answer('/api/v1/batches/b1', batch);
  }

  async function answer(url: string, body: object): Promise<void> {
    const call = await vi.waitFor(() => {
      TestBed.tick();
      return http.expectOne((request) => request.url === url);
    });
    call.flush(body);
    await Promise.resolve();
    TestBed.tick();
  }

  function boxes(status = 'SerialReserved'): object {
    return { items: [{ ...box, status }], pageNumber: 1, pageSize: 20, total: 1 };
  }

  function click(parent: Element, text: string): void {
    const button = [...parent.querySelectorAll('button')].find(
      (item) => item.textContent?.trim() === text,
    );
    if (!button) throw new Error(`No button "${text}"`);
    button.click();
  }
});
