import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { Injectable, computed, inject, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { environment } from '../../../environments/environment';
import { ChangePasswordRequest, LoginRequest, Session } from './auth.model';

export const authUrl = `${environment.apiBaseUrl}/v1/auth`;

/**
 * Keeps the access token in memory only. The refresh token is in a cookie that
 * JavaScript cannot read, so a malicious script cannot steal a long login.
 */
@Injectable({ providedIn: 'root' })
export class AuthService {
  private readonly http = inject(HttpClient);
  private readonly session = signal<Session | null>(null);
  private runningRefresh: Promise<boolean> | null = null;
  private restored: Promise<boolean> | null = null;

  readonly user = computed(() => this.session()?.user ?? null);
  readonly accessToken = computed(() => this.session()?.accessToken ?? null);

  async login(request: LoginRequest): Promise<void> {
    this.session.set(await firstValueFrom(this.http.post<Session>(`${authUrl}/login`, request)));
  }

  async changePassword(request: ChangePasswordRequest): Promise<void> {
    this.session.set(
      await firstValueFrom(this.http.post<Session>(`${authUrl}/change-password`, request)),
    );
  }

  async logout(): Promise<void> {
    await firstValueFrom(this.http.post<void>(`${authUrl}/logout`, null));
    this.session.set(null);
  }

  /** Runs once after the page loads, so F5 does not end the login. */
  async isLoggedIn(): Promise<boolean> {
    this.restored ??= this.refresh();
    await this.restored;
    return this.session() !== null;
  }

  /** Gets a new access token. Calls at the same time share one request. */
  refresh(): Promise<boolean> {
    this.runningRefresh ??= this.refreshInOneTab().finally(() => (this.runningRefresh = null));
    return this.runningRefresh;
  }

  /**
   * A refresh token works only once, and all browser tabs share it. The lock makes
   * the tabs take turns; without it the API would see a used token and end the login.
   */
  private refreshInOneTab(): Promise<boolean> {
    return 'locks' in navigator
      ? navigator.locks.request('pt-refresh', () => this.sendRefresh())
      : this.sendRefresh();
  }

  private async sendRefresh(): Promise<boolean> {
    try {
      const session = await firstValueFrom(
        this.http.post<Session | null>(`${authUrl}/refresh`, null),
      );
      this.session.set(session);
      return session !== null;
    } catch (error) {
      // Only the API can end a login. A lost connection does not.
      if (error instanceof HttpErrorResponse && error.status === 401) {
        this.session.set(null);
      }
      return false;
    }
  }
}
