import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { CanActivateFn, UrlTree, provideRouter } from '@angular/router';
import { changePasswordGuard, homeGuard, loggedInGuard, roleGuard } from './auth.guard';
import { User } from './auth.model';
import { AuthService } from './auth.service';

const admin: User = {
  email: 'admin@pharmatrace.test',
  role: 'Admin',
  companyName: null,
  mustChangePassword: false,
};
const operator: User = {
  email: 'user@factory.test',
  role: 'FactoryOperator',
  companyName: 'Nile Factory',
  mustChangePassword: false,
};

describe('guards', () => {
  const user = signal<User | null>(null);

  beforeEach(() => {
    const auth = { user, isLoggedIn: () => Promise.resolve(user() !== null) };
    TestBed.configureTestingModule({
      providers: [provideRouter([]), { provide: AuthService, useValue: auth }],
    });
  });

  it('sends a visitor to the login screen', async () => {
    user.set(null);
    expect(await run(loggedInGuard)).toBe('/login');
    expect(await run(changePasswordGuard)).toBe('/login');
  });

  it('keeps a user with a temporary password on the password screen', async () => {
    user.set({ ...operator, mustChangePassword: true });
    expect(await run(loggedInGuard)).toBe('/change-password');
    expect(await run(changePasswordGuard)).toBe(true);
  });

  it('opens the Admin screens only for the Admin', async () => {
    user.set(operator);
    expect(await run(loggedInGuard)).toBe(true);
    expect(await run(roleGuard('Admin'))).toBe('/');
    expect(await run(roleGuard('Admin', 'FactoryOperator'))).toBe(true);
    expect(await run(homeGuard)).toBe(true);

    user.set(admin);
    expect(await run(roleGuard('Admin'))).toBe(true);
    expect(await run(homeGuard)).toBe('/companies');
  });

  async function run(guard: CanActivateFn): Promise<unknown> {
    const result = await TestBed.runInInjectionContext(() => guard({} as never, {} as never));
    return result instanceof UrlTree ? result.toString() : result;
  }
});
