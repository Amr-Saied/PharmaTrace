import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { CompanyType } from '../identity.model';
import { CompanyPageComponent } from './company-page.component';

const product = {
  id: 'p1',
  gtin: '09506000134352',
  name: 'Demorin 250 mg',
  manufacturerId: 'c1',
  manufacturerName: 'Nile',
  hasBatches: true,
};

describe('CompanyPageComponent', () => {
  let fixture: ComponentFixture<CompanyPageComponent>;
  let page: HTMLElement;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([])],
    });
    fixture = TestBed.createComponent(CompanyPageComponent);
    page = fixture.nativeElement as HTMLElement;
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    http.verify();
    document.querySelector('.cdk-overlay-container')?.remove();
  });

  it('shows a few products of a factory, and all of them in a table', async () => {
    await open('Factory');
    const short = await answer('/api/v1/products', [product], 24);
    expect(short.get('manufacturerId')).toBe('c1');
    expect(short.get('pageSize')).toBe('5');
    expect(page.textContent).toContain('Demorin 250 mg');
    expect(page.textContent).toContain('Page 1 of 5');
    expect(page.textContent).toContain('GS1 company prefix9506020');

    [...page.querySelectorAll('button')]
      .find((button) => button.textContent?.trim() === 'Show all in a table')!
      .click();
    const full = await answer('/api/v1/products', [product, { ...product, id: 'p2' }], 2);

    expect(full.get('manufacturerId')).toBe('c1');
    expect(full.get('pageSize')).toBe('100');
    expect(document.querySelectorAll('mat-dialog-container tbody tr')).toHaveLength(2);
  });

  it('shows no products for a pharmacy', async () => {
    await open('Pharmacy');

    http.expectNone((request) => request.url === '/api/v1/products');
    expect(page.textContent).not.toContain('Products');
    expect(page.textContent).not.toContain('GS1');
  });

  async function open(type: CompanyType): Promise<void> {
    fixture.componentRef.setInput('id', 'c1');
    fixture.detectChanges();
    (await vi.waitFor(() => http.expectOne('/api/v1/companies/c1'))).flush({
      id: 'c1',
      name: 'Nile',
      type,
      isActive: true,
      gs1Prefix: type === 'Factory' ? '9506020' : null,
    });
    await answer('/api/v1/locations', [], 0);
    await answer('/api/v1/users', [], 0);
  }

  async function answer(url: string, items: unknown[], total: number) {
    const call = await vi.waitFor(() => {
      TestBed.tick();
      return http.expectOne((request) => request.url === url);
    });
    const pageSize = Number(call.request.params.get('pageSize') ?? 20);
    call.flush({ items, pageNumber: 1, pageSize, total });
    // Not whenStable: the other lists on this page still wait for their answer.
    await Promise.resolve();
    TestBed.tick();
    return call.request.params;
  }
});
