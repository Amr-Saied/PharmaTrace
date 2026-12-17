import { HttpErrorResponse } from '@angular/common/http';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { Router } from '@angular/router';
import { AuthService } from '@core/auth/auth.service';
import { LoginPageComponent } from './login-page.component';

describe('LoginPageComponent', () => {
  const login = vi.fn<AuthService['login']>();
  const navigateByUrl = vi.fn();
  let fixture: ComponentFixture<LoginPageComponent>;
  let page: HTMLElement;

  beforeEach(async () => {
    login.mockReset();
    navigateByUrl.mockReset();
    TestBed.configureTestingModule({
      providers: [
        { provide: AuthService, useValue: { login } },
        { provide: Router, useValue: { navigateByUrl } },
      ],
    });
    fixture = TestBed.createComponent(LoginPageComponent);
    page = fixture.nativeElement as HTMLElement;
    await fixture.whenStable();
  });

  it('signs in and opens the start page', async () => {
    login.mockResolvedValue();
    await signIn('admin@pharmatrace.test', 'right');

    expect(login).toHaveBeenCalledWith({ email: 'admin@pharmatrace.test', password: 'right' });
    expect(navigateByUrl).toHaveBeenCalledWith('/');
  });

  it('says what is wrong when the API refuses', async () => {
    login.mockRejectedValue(new HttpErrorResponse({ status: 401 }));
    await signIn('admin@pharmatrace.test', 'wrong');

    expect(page.querySelector('.problem')?.textContent).toContain('Email or password is wrong');
    expect(navigateByUrl).not.toHaveBeenCalled();
  });

  it('tells a deactivated user to ask the Admin', async () => {
    login.mockRejectedValue(new HttpErrorResponse({ status: 403 }));
    await signIn('user@factory.test', 'right');

    expect(page.querySelector('.problem')?.textContent).toContain('not active');
  });

  it('does not blame the password when there is no connection', async () => {
    login.mockRejectedValue(new HttpErrorResponse({ status: 0 }));
    await signIn('admin@pharmatrace.test', 'right');

    expect(page.querySelector('.problem')?.textContent).toContain('does not answer');
  });

  it('does not call the API when the form is not complete', async () => {
    await signIn('admin', '');

    expect(login).not.toHaveBeenCalled();
    expect(page.textContent).toContain('Write your password');
  });

  it('shows and hides the password without sending the form', async () => {
    const input = page.querySelector<HTMLInputElement>('input[formControlName=password]');
    const button = page.querySelector<HTMLButtonElement>('button.show');
    expect(input?.type).toBe('password');

    button?.click();
    await fixture.whenStable();
    expect(input?.type).toBe('text');
    expect(button?.getAttribute('aria-label')).toBe('Hide password');

    button?.click();
    await fixture.whenStable();
    expect(input?.type).toBe('password');
    expect(login).not.toHaveBeenCalled();
  });

  async function signIn(email: string, password: string): Promise<void> {
    type('input[type=email]', email);
    type('input[formControlName=password]', password);
    page.querySelector('form')?.dispatchEvent(new Event('submit'));
    await fixture.whenStable();
  }

  function type(selector: string, value: string): void {
    const input = page.querySelector<HTMLInputElement>(selector);
    if (!input) throw new Error(`No ${selector}`);
    input.value = value;
    input.dispatchEvent(new Event('input'));
  }
});
