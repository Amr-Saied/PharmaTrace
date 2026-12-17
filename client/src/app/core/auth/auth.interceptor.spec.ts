import { HttpClient, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Router } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { User } from './auth.model';
import { authInterceptor } from './auth.interceptor';
import { AuthService } from './auth.service';

describe('authInterceptor', () => {
  const token = signal<string | null>(null);
  const user = signal<User | null>(null);
  const refresh = vi.fn<() => Promise<boolean>>();
  const navigateByUrl = vi.fn();
  let client: HttpClient;
  let http: HttpTestingController;

  beforeEach(() => {
    token.set('old');
    user.set({
      email: 'admin@pharmatrace.test',
      role: 'Admin',
      companyName: null,
      mustChangePassword: false,
    });
    refresh.mockReset();
    navigateByUrl.mockReset();
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(withInterceptors([authInterceptor])),
        provideHttpClientTesting(),
        { provide: AuthService, useValue: { accessToken: token, user, refresh } },
        { provide: Router, useValue: { navigateByUrl } },
      ],
    });
    client = TestBed.inject(HttpClient);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('sends the token to our API and to nobody else', () => {
    client.get('/api/v1/products').subscribe();
    client.get('https://example.com/data').subscribe();

    const ours = http.expectOne('/api/v1/products');
    const other = http.expectOne('https://example.com/data');
    expect(ours.request.headers.get('Authorization')).toBe('Bearer old');
    expect(other.request.headers.has('Authorization')).toBe(false);
  });

  it('gets a new token and sends the request again after a 401', async () => {
    refresh.mockImplementation(async () => {
      token.set('new');
      return true;
    });

    const answer = firstValueFrom(client.get('/api/v1/products'));
    http.expectOne('/api/v1/products').flush(null, { status: 401, statusText: 'Unauthorized' });
    const again = await vi.waitFor(() => http.expectOne('/api/v1/products'));
    again.flush(['ok']);

    expect(again.request.headers.get('Authorization')).toBe('Bearer new');
    expect(await answer).toEqual(['ok']);
  });

  it('opens the login screen when the login has ended', async () => {
    refresh.mockImplementation(async () => {
      user.set(null);
      return false;
    });

    const answer = firstValueFrom(client.get('/api/v1/products'));
    http.expectOne('/api/v1/products').flush(null, { status: 401, statusText: 'Unauthorized' });

    await expect(answer).rejects.toMatchObject({ status: 401 });
    expect(navigateByUrl).toHaveBeenCalledWith('/login');
  });
});
