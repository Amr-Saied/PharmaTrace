import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { AuthService } from './auth.service';

// Guards only choose the right screen. The API is what protects the data.

export const loggedInGuard: CanActivateFn = async () => {
  const router = inject(Router);
  return (await inject(AuthService).isLoggedIn()) || router.parseUrl('/login');
};

export const loggedOutGuard: CanActivateFn = async () => {
  const router = inject(Router);
  return !(await inject(AuthService).isLoggedIn()) || router.parseUrl('/');
};
