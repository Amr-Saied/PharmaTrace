import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { Session } from './auth.model';
import { AuthService } from './auth.service';

const session: Session = {
  accessToken: 'access-1',
  expiresAt: '2026-12-16T12:15:00Z',
  user: {
    email: 'admin@pharmatrace.test',
    role: 'Admin',
    companyName: null,
    mustChangePassword: false,
  },
};

describe('AuthService', () => {
  let auth: AuthService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    auth = TestBed.inject(AuthService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('continues the login after the page loads again', async () => {
    const loggedIn = auth.isLoggedIn();
    (await nextRefresh(http)).flush(session);

    expect(await loggedIn).toBe(true);
    expect(auth.user()?.role).toBe('Admin');
  });

  it('is logged out when the browser has no login cookie', async () => {
    const loggedIn = auth.isLoggedIn();
    (await nextRefresh(http)).flush(null, { status: 204, statusText: 'No Content' });

    expect(await loggedIn).toBe(false);
    expect(auth.user()).toBeNull();
  });

  it('sends one request when two parts of the app refresh together', async () => {
    const both = Promise.all([auth.refresh(), auth.refresh()]);
    (await nextRefresh(http)).flush(session);

    expect(await both).toEqual([true, true]);
  });

  it('keeps the login when the connection is lost', async () => {
    const first = auth.refresh();
    (await nextRefresh(http)).flush(session);
    await first;

    const second = auth.refresh();
    (await nextRefresh(http)).error(new ProgressEvent('error'));

    expect(await second).toBe(false);
    expect(auth.user()).not.toBeNull();
  });
});

async function nextRefresh(http: HttpTestingController) {
  return vi.waitFor(() => http.expectOne('/api/v1/auth/refresh'));
}
