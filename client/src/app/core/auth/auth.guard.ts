import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { Role } from './auth.model';
import { AuthService } from './auth.service';

// Guards only choose the right screen. The API is what protects the data.

export const loggedInGuard: CanActivateFn = async () => {
  const router = inject(Router);
  const auth = inject(AuthService);
  if (!(await auth.isLoggedIn())) {
    return router.parseUrl('/login');
  }
  return !auth.user()?.mustChangePassword || router.parseUrl('/change-password');
};

/** Also allows a user who still has a temporary password. */
export const changePasswordGuard: CanActivateFn = async () => {
  const router = inject(Router);
  return (await inject(AuthService).isLoggedIn()) || router.parseUrl('/login');
};

export const loggedOutGuard: CanActivateFn = async () => {
  const router = inject(Router);
  return !(await inject(AuthService).isLoggedIn()) || router.parseUrl('/');
};

/** Opens the screen only for these roles. Others go to their start page. */
export function roleGuard(...roles: Role[]): CanActivateFn {
  return () => {
    const role = inject(AuthService).user()?.role;
    return (role !== undefined && roles.includes(role)) || inject(Router).parseUrl('/');
  };
}

/** The Admin starts on the list of companies. */
export const homeGuard: CanActivateFn = () =>
  inject(AuthService).user()?.role !== 'Admin' || inject(Router).parseUrl('/companies');
