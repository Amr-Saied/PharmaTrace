import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { Batch } from '../catalog.model';
import { ProductBatchesComponent } from './product-batches.component';

const planned: Batch = {
  id: 'b1',
  productId: 'p1',
  batchNumber: 'B-1',
  expiryDate: '2080-12-31',
  plannedQuantity: 1000,
  status: 'Planned',
};

describe('ProductBatchesComponent', () => {
  let fixture: ComponentFixture<ProductBatchesComponent>;
  let page: HTMLElement;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([])],
    });
    fixture = TestBed.createComponent(ProductBatchesComponent);
    page = fixture.nativeElement as HTMLElement;
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    http.verify();
    document.querySelector('.cdk-overlay-container')?.remove();
  });

  it('gives the Admin no buttons that change a batch', async () => {
    await open(false, [planned]);

    expect(page.textContent).toContain('B-1');
    expect(page.querySelectorAll('button')).toHaveLength(0);
  });

  it.each(['Active', 'Cancelled'] as const)(
    'does not offer changes for status %s',
    async (status) => {
      await open(true, [{ ...planned, status }]);

      expect(page.querySelector('.pt-badge')?.textContent).toBe(status);
      expect(buttonTexts()).toEqual(['Add batch']);
    },
  );

  it('edits a batch with its saved values', async () => {
    await open(true, [planned]);
    click(page, 'Edit');
    await fixture.whenStable();

    type('plannedQuantity', '2500');
    page.querySelector('form')?.dispatchEvent(new Event('submit'));

    const request = http.expectOne({ method: 'PUT', url: '/api/v1/batches/b1' });
    expect(request.request.body).toEqual({
      batchNumber: 'B-1',
      expiryDate: '2080-12-31',
      plannedQuantity: 2500,
    });
    request.flush({ ...planned, plannedQuantity: 2500 });
    await answerList([{ ...planned, plannedQuantity: 2500 }]);

    expect(page.querySelector('form')).toBeNull();
    expect(page.textContent).toContain('2,500');
  });

  it('does not send a batch that is too big', async () => {
    await open(true, []);
    click(page, 'Add batch');
    await fixture.whenStable();

    type('batchNumber', 'B-2');
    type('expiryDate', '2080-01-01');
    type('plannedQuantity', '100001');
    page.querySelector('form')?.dispatchEvent(new Event('submit'));
    await fixture.whenStable();

    http.expectNone({ method: 'POST' });
    expect(page.textContent).toContain('100,000');
  });

  it('cancels a batch only after a confirmation', async () => {
    await open(true, [planned]);
    click(page, 'Cancel batch');
    await fixture.whenStable();
    http.expectNone('/api/v1/batches/b1/cancel');

    click(document.querySelector('mat-dialog-container')!, 'Cancel this batch');
    (await vi.waitFor(() => http.expectOne('/api/v1/batches/b1/cancel'))).flush(planned);
    await answerList([{ ...planned, status: 'Cancelled' }]);

    expect(buttonTexts()).toEqual(['Add batch']);
  });

  async function open(canChange: boolean, items: Batch[]): Promise<void> {
    fixture.componentRef.setInput('productId', 'p1');
    fixture.componentRef.setInput('canChange', canChange);
    fixture.detectChanges();
    await answerList(items);
  }

  async function answerList(items: Batch[]): Promise<void> {
    const request = await vi.waitFor(() => {
      TestBed.tick();
      return http.expectOne('/api/v1/batches?productId=p1&sort=ExpiryFirst&page=1');
    });
    request.flush({ items, pageNumber: 1, pageSize: 20, total: items.length });
    await fixture.whenStable();
  }

  function type(field: string, value: string): void {
    const input = page.querySelector<HTMLInputElement>(`input[formControlName=${field}]`)!;
    input.value = value;
    input.dispatchEvent(new Event('input'));
  }

  function buttonTexts(): string[] {
    return [...page.querySelectorAll('button')].map((button) => button.textContent?.trim() ?? '');
  }

  function click(parent: Element, text: string): void {
    const button = [...parent.querySelectorAll('button')].find(
      (item) => item.textContent?.trim() === text,
    );
    if (!button) throw new Error(`No button "${text}"`);
    button.click();
  }
});
