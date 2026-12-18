import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { Company, CompanyUser } from '../identity.model';
import { CompanyUsersComponent } from './company-users.component';

const company: Company = {
  id: 'c1',
  name: 'Nile Factory',
  type: 'Factory',
  isActive: true,
  gs1Prefix: null,
};
const user: CompanyUser = {
  id: 'u1',
  companyId: 'c1',
  email: 'user@factory.test',
  role: 'FactoryOperator',
  isActive: true,
  mustChangePassword: false,
};

describe('CompanyUsersComponent', () => {
  let fixture: ComponentFixture<CompanyUsersComponent>;
  let page: HTMLElement;
  let http: HttpTestingController;

  beforeEach(async () => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    fixture = TestBed.createComponent(CompanyUsersComponent);
    fixture.componentRef.setInput('company', company);
    page = fixture.nativeElement as HTMLElement;
    http = TestBed.inject(HttpTestingController);
    fixture.detectChanges();
    await answerList([user]);
  });

  afterEach(() => {
    http.verify();
    document.querySelector('.cdk-overlay-container')?.remove();
  });

  it('shows the temporary password once after adding a user', async () => {
    click(page, 'Add user');
    await fixture.whenStable();
    const input = page.querySelector<HTMLInputElement>('input[type=email]')!;
    input.value = 'new@factory.test';
    input.dispatchEvent(new Event('input'));
    page.querySelector('form')?.dispatchEvent(new Event('submit'));

    const request = http.expectOne({ method: 'POST', url: '/api/v1/users' });
    expect(request.request.body).toEqual({ companyId: 'c1', email: 'new@factory.test' });
    request.flush({ userId: 'u2', email: 'new@factory.test', temporaryPassword: 'aaaa-bbbb' });
    await answerList([user]);

    expect(document.querySelector('mat-dialog-container')?.textContent).toContain('aaaa-bbbb');
    expect(page.querySelector('form')).toBeNull();
  });

  it('deactivates a user only after a confirmation', async () => {
    click(page, 'Deactivate');
    await fixture.whenStable();
    http.expectNone('/api/v1/users/u1/active');

    click(document.querySelector('mat-dialog-container')!, 'Deactivate user');
    const request = await vi.waitFor(() => http.expectOne('/api/v1/users/u1/active'));
    expect(request.request.body).toEqual({ isActive: false });
    request.flush({ ...user, isActive: false });
    await answerList([{ ...user, isActive: false }]);

    expect(page.textContent).toContain('Not active');
  });

  it('changes nothing when the Admin cancels', async () => {
    click(page, 'New password');
    await fixture.whenStable();
    click(document.querySelector('mat-dialog-container')!, 'Cancel');
    await fixture.whenStable();

    http.expectNone('/api/v1/users/u1/reset-password');
  });

  async function answerList(items: CompanyUser[]): Promise<void> {
    const request = await vi.waitFor(() => {
      TestBed.tick();
      return http.expectOne('/api/v1/users?page=1&companyId=c1');
    });
    request.flush({ items, pageNumber: 1, pageSize: 20, total: items.length });
    await fixture.whenStable();
  }

  function click(parent: Element, text: string): void {
    const button = [...parent.querySelectorAll('button')].find(
      (item) => item.textContent?.trim() === text,
    );
    if (!button) throw new Error(`No button "${text}"`);
    button.click();
  }
});
