import { HttpErrorResponse, HttpInterceptorFn, HttpRequest } from '@angular/common/http';
import { inject } from '@angular/core';
import { Router } from '@angular/router';
import { catchError, from, switchMap, throwError } from 'rxjs';
import { environment } from '../../../environments/environment';
import { AuthService, authUrl } from './auth.service';

const loginUrls = ['login', 'refresh', 'logout'].map((name) => `${authUrl}/${name}`);

/** Adds the access token. When it has expired, gets a new one and sends the request again once. */
export const authInterceptor: HttpInterceptorFn = (request, next) => {
  const auth = inject(AuthService);
  const router = inject(Router);

  // Never send the token to another website.
  if (!request.url.startsWith(`${environment.apiBaseUrl}/`) || loginUrls.includes(request.url)) {
    return next(request);
  }

  return next(withToken(request, auth.accessToken())).pipe(
    catchError((error: unknown) => {
      if (!(error instanceof HttpErrorResponse) || error.status !== 401) {
        return throwError(() => error);
      }

      return from(auth.refresh()).pipe(
        switchMap((refreshed) => {
          if (refreshed) {
            return next(withToken(request, auth.accessToken()));
          }
          if (auth.user() === null) {
            void router.navigateByUrl('/login');
          }
          return throwError(() => error);
        }),
      );
    }),
  );
};

function withToken(request: HttpRequest<unknown>, token: string | null): HttpRequest<unknown> {
  return token === null
    ? request
    : request.clone({ setHeaders: { Authorization: `Bearer ${token}` } });
}
